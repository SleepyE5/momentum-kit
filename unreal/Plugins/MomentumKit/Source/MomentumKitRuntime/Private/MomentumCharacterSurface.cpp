// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumCharacterSurface.h"

#include "CollisionShape.h"
#include "Components/CapsuleComponent.h"
#include "Engine/HitResult.h"
#include "Engine/World.h"

namespace
{
	constexpr double WalkableNormalZ = 0.6;
	constexpr double StepHeightCm = 30.0;
	constexpr int32 WallProbes = 8;
	constexpr int32 LiftSteps = 4;

	void MoveCapsule(UCapsuleComponent& Capsule, const FVector& Delta, FHitResult* OutHit = nullptr)
	{
		Capsule.MoveComponent(Delta, Capsule.GetComponentQuat(), true, OutHit, MOVECOMP_NoFlags, ETeleportType::None);
	}

	bool IsWalkable(const FHitResult& Hit)
	{
		return Hit.ImpactNormal.Z >= WalkableNormalZ;
	}
}

void FMomentumCharacterSurface::Bind(UCapsuleComponent* InCapsule, const FMomentumParams* InParams)
{
	Capsule = InCapsule;
	Params = InParams;

	if (InCapsule == nullptr || Params == nullptr)
	{
		return;
	}

	InCapsule->GetScaledCapsuleSize(CapsuleRadiusCm, CapsuleHalfHeightCm);

	const float SkinCm = FMath::Max(0.5f, Params->SkinWidth * Params->UnitsPerMeter);
	GroundProbeDistanceCm = SkinCm + 1.0f;
	WallProbeDistanceCm = SkinCm + 1.0f;

	QueryParams = FCollisionQueryParams(SCENE_QUERY_STAT(MomentumSurface), false, InCapsule->GetOwner());
	UpdateProbes();
}

void FMomentumCharacterSurface::Unbind()
{
	Capsule.Reset();
	Params = nullptr;
	Ground.Reset();
	bGrounded = false;
	WallDirection = FVector2D::ZeroVector;
}

int32 FMomentumCharacterSurface::GetWallNormalX() const
{
	return FMath::Abs(WallDirection.X) > 0.5 ? (WallDirection.X > 0.0 ? 1 : -1) : 0;
}

FVector FMomentumCharacterSurface::GetPositionMetres() const
{
	return IsBound() && Params ? GetCapsuleCenterCm() / Params->UnitsPerMeter : FVector::ZeroVector;
}

void FMomentumCharacterSurface::SetPositionMetres(const FVector& NewPositionMetres)
{
	if (UCapsuleComponent* Cap = Capsule.Get(); Cap && Params)
	{
		Cap->SetWorldLocation(NewPositionMetres * Params->UnitsPerMeter, false, nullptr, ETeleportType::TeleportPhysics);
		Ground.Reset();
		UpdateProbes();
	}
}

FVector FMomentumCharacterSurface::GetCapsuleCenterCm() const
{
	const UCapsuleComponent* Cap = Capsule.Get();
	return Cap ? Cap->GetComponentLocation() : FVector::ZeroVector;
}

FCollisionShape FMomentumCharacterSurface::CapsuleShape() const
{
	return FCollisionShape::MakeCapsule(CapsuleRadiusCm, CapsuleHalfHeightCm);
}

FMomentumContact FMomentumCharacterSurface::Move(const FVector2D& PlanarDeltaMetres, float VerticalDeltaMetres)
{
	FMomentumContact Contact;

	UCapsuleComponent* Cap = Capsule.Get();
	if (Cap == nullptr || Params == nullptr)
	{
		return Contact;
	}

	const float Units = Params->UnitsPerMeter;
	const FVector Before = Cap->GetComponentLocation();
	const FVector Planar(PlanarDeltaMetres.X * Units, PlanarDeltaMetres.Y * Units, 0.0);
	const bool bOnGround = bGrounded && VerticalDeltaMetres == 0.0f;
	BlockedDeltaCm = FVector::ZeroVector;

	if (!Planar.IsNearlyZero())
	{
		FHitResult Hit;
		if (MovePlanar(Planar, bOnGround, Hit))
		{
			const FVector Moved = Cap->GetComponentLocation() - Before;
			BlockedDeltaCm = FVector(Planar.X - Moved.X, Planar.Y - Moved.Y, 0.0);

			const double IntoWall = FMath::Abs(Hit.Normal.X) >= FMath::Abs(Hit.Normal.Y) ? -Hit.Normal.X : -Hit.Normal.Y;
			Contact.bBlockedPlanar = BlockedDeltaCm.Size() > 0.1;
			Contact.PlanarBlockSign = IntoWall > 0.0 ? 1 : (IntoWall < 0.0 ? -1 : 0);
		}

		if (bOnGround)
		{
			SnapToGround(Planar.Size());
		}
	}

	if (VerticalDeltaMetres != 0.0f)
	{
		FHitResult Hit;
		MoveCapsule(*Cap, FVector(0.0, 0.0, VerticalDeltaMetres * Units), &Hit);
		Contact.bBlockedUp = Hit.bBlockingHit && VerticalDeltaMetres > 0.0f;
		Contact.bBlockedDown = Hit.bBlockingHit && VerticalDeltaMetres < 0.0f;
	}

	const FVector Moved = Cap->GetComponentLocation() - Before;
	Contact.PlanarDistanceTravelled = FVector2D(Moved.X, Moved.Y) / Units;
	Contact.VerticalDistanceTravelled = Moved.Z / Units;

	UpdateProbes();
	return Contact;
}

// Returns true if something that cannot be walked on or stepped over was in the way.
bool FMomentumCharacterSurface::MovePlanar(const FVector& Delta, bool bOnGround, FHitResult& OutHit)
{
	UCapsuleComponent& Cap = *Capsule.Get();
	MoveCapsule(Cap, Delta, &OutHit);
	if (!OutHit.bBlockingHit)
	{
		return false;
	}

	FVector Rest = Delta * (1.0 - OutHit.Time);

	if (IsWalkable(OutHit))
	{
		Rest.Z = -(OutHit.ImpactNormal.X * Rest.X + OutHit.ImpactNormal.Y * Rest.Y) / OutHit.ImpactNormal.Z;
		MoveCapsule(Cap, Rest, &OutHit);
		return OutHit.bBlockingHit && !IsWalkable(OutHit);
	}

	if (bOnGround && StepUp(Rest))
	{
		return false;
	}

	const FVector Wall = FVector(OutHit.Normal.X, OutHit.Normal.Y, 0.0).GetSafeNormal();
	MoveCapsule(Cap, FVector::VectorPlaneProject(Rest, Wall));
	return true;
}

bool FMomentumCharacterSurface::StepUp(const FVector& Delta)
{
	UCapsuleComponent& Cap = *Capsule.Get();
	const FVector Start = Cap.GetComponentLocation();
	const FVector Up(0.0, 0.0, StepHeightCm);

	// Reach at least a little way onto the step, or the capsule's round bottom slides back off it.
	const FVector Forward = Delta.GetSafeNormal() * FMath::Max(Delta.Size(), 2.0);

	FHitResult Hit;
	MoveCapsule(Cap, Up, &Hit);
	MoveCapsule(Cap, Forward, &Hit);
	const bool bForward = !Hit.bBlockingHit;
	MoveCapsule(Cap, -Up, &Hit);

	if (!bForward || (Hit.bBlockingHit && !IsWalkable(Hit)))
	{
		Cap.SetWorldLocation(Start);
		return false;
	}

	return true;
}

// Keeps a grounded body on ground that falls away in front of it.
void FMomentumCharacterSurface::SnapToGround(float PlanarDistance)
{
	const double Steepest = FMath::Sqrt(1.0 - WalkableNormalZ * WalkableNormalZ) / WalkableNormalZ;
	const FVector Down(0.0, 0.0, -(PlanarDistance * Steepest + GroundProbeDistanceCm));
	const FVector Center = GetCapsuleCenterCm();

	FHitResult Hit;
	if (BlockingProbe(Center, Center + Down, CapsuleShape(), Hit) && IsWalkable(Hit))
	{
		MoveCapsule(*Capsule.Get(), Down);
	}
}

bool FMomentumCharacterSurface::TryCornerNudge(float MaxUpDistanceMetres)
{
	UCapsuleComponent* Cap = Capsule.Get();
	if (Cap == nullptr || Params == nullptr || MaxUpDistanceMetres <= 0.0f || BlockedDeltaCm.IsNearlyZero())
	{
		return false;
	}

	const float MaxUpCm = MaxUpDistanceMetres * Params->UnitsPerMeter;
	const FVector Center = Cap->GetComponentLocation();
	const FVector Forward = BlockedDeltaCm + BlockedDeltaCm.GetSafeNormal();

	// Smallest lift first. Each has to fit overhead and past the corner it is meant to clear.
	for (int32 Step = 1; Step <= LiftSteps; Step++)
	{
		const FVector Lift(0.0, 0.0, MaxUpCm * Step / LiftSteps);
		FHitResult Hit;

		if (BlockingProbe(Center, Center + Lift, CapsuleShape(), Hit))
		{
			return false;
		}

		if (!BlockingProbe(Center + Lift, Center + Lift + Forward, CapsuleShape(), Hit))
		{
			MoveCapsule(*Cap, Lift);
			UpdateProbes();
			return true;
		}
	}

	return false;
}

void FMomentumCharacterSurface::CarryWithGround()
{
	bCarried = false;

	UCapsuleComponent* Cap = Capsule.Get();
	const UPrimitiveComponent* Platform = Ground.Get();
	if (Cap == nullptr || Platform == nullptr || !bGrounded)
	{
		return;
	}

	const FTransform Now = Platform->GetComponentTransform();
	const FVector Center = Cap->GetComponentLocation();
	const FVector Delta = Now.TransformPosition(LastGroundTransform.InverseTransformPosition(Center)) - Center;
	LastGroundTransform = Now;

	if (!Delta.IsNearlyZero(0.001))
	{
		// The platform may already have moved into the capsule, so do not sweep.
		Cap->SetWorldLocation(Center + Delta);
		bCarried = true;
		UpdateProbes();
	}
}

bool FMomentumCharacterSurface::SetHalfHeightCm(float NewHalfHeightCm)
{
	UCapsuleComponent* Cap = Capsule.Get();
	if (Cap == nullptr)
	{
		return false;
	}

	const double Change = NewHalfHeightCm - CapsuleHalfHeightCm;
	const FVector Center = Cap->GetComponentLocation();

	FHitResult Hit;
	if (Change > 0.0 && BlockingProbe(Center, Center + FVector(0.0, 0.0, Change * 2.0), CapsuleShape(), Hit))
	{
		return false;
	}

	Cap->SetCapsuleHalfHeight(NewHalfHeightCm);
	Cap->SetWorldLocation(Center + FVector(0.0, 0.0, Change));
	CapsuleHalfHeightCm = NewHalfHeightCm;
	return true;
}

void FMomentumCharacterSurface::UpdateProbes()
{
	if (IsBound() && Params)
	{
		ProbeGround();
		ProbeWalls();
	}
}

void FMomentumCharacterSurface::ProbeGround()
{
	// A sphere almost as wide as the capsule, so standing on a ledge edge still counts as grounded.
	const float Radius = FMath::Max(1.0f, CapsuleRadiusCm - 1.0f);
	const FVector Start = GetCapsuleCenterCm() - FVector(0.0, 0.0, CapsuleHalfHeightCm - CapsuleRadiusCm);
	const FVector End = Start - FVector(0.0, 0.0, GroundProbeDistanceCm + 1.0f);

	FHitResult Hit;
	bGrounded = BlockingProbe(Start, End, FCollisionShape::MakeSphere(Radius), Hit) && IsWalkable(Hit);

	UPrimitiveComponent* Found = bGrounded ? Hit.GetComponent() : nullptr;
	if (Found != Ground.Get())
	{
		Ground = Found;
		LastGroundTransform = Found ? Found->GetComponentTransform() : FTransform::Identity;
	}
}

void FMomentumCharacterSurface::ProbeWalls()
{
	const float Radius = FMath::Max(1.0f, CapsuleRadiusCm - 1.0f);
	const FCollisionShape Shape = FCollisionShape::MakeSphere(Radius);
	const FVector Center = GetCapsuleCenterCm();
	double Best = TNumericLimits<double>::Max();
	WallDirection = FVector2D::ZeroVector;

	for (int32 Index = 0; Index < WallProbes; Index++)
	{
		const double Angle = UE_DOUBLE_TWO_PI * Index / WallProbes;
		const FVector Direction(FMath::Cos(Angle), FMath::Sin(Angle), 0.0);

		FHitResult Hit;
		if (BlockingProbe(Center, Center + Direction * (WallProbeDistanceCm + 1.0f), Shape, Hit)
			&& FVector::DotProduct(Hit.ImpactNormal, Direction) < -0.7
			&& Hit.Distance < Best)
		{
			Best = Hit.Distance;
			WallDirection = FVector2D(-Hit.ImpactNormal.X, -Hit.ImpactNormal.Y).GetSafeNormal();
		}
	}
}

bool FMomentumCharacterSurface::BlockingProbe(const FVector& Start, const FVector& End, const FCollisionShape& Shape, FHitResult& OutHit) const
{
	const UCapsuleComponent* Cap = Capsule.Get();
	const UWorld* World = Cap ? Cap->GetWorld() : nullptr;
	if (World == nullptr)
	{
		return false;
	}

	// Same collision setup as the capsule, so a probe never disagrees with the sweep that moved it.
	const FName Profile = Cap->GetCollisionProfileName();
	return Profile.IsNone()
		? World->SweepSingleByChannel(OutHit, Start, End, FQuat::Identity, ECC_Pawn, Shape, QueryParams)
		: World->SweepSingleByProfile(OutHit, Start, End, FQuat::Identity, Profile, Shape, QueryParams);
}
