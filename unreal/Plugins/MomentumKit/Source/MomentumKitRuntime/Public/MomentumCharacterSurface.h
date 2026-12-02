// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CollisionQueryParams.h"
#include "CoreMinimal.h"
#include "MomentumTypes.h"

class UCapsuleComponent;
class UPrimitiveComponent;
struct FCollisionShape;
struct FHitResult;

/** Moves an ACharacter's capsule. Takes metres and converts to centimetres. */
class MOMENTUMKITRUNTIME_API FMomentumCharacterSurface : public IMomentumSurface
{
public:
	void Bind(UCapsuleComponent* InCapsule, const FMomentumParams* InParams);
	void Unbind();

	bool IsBound() const { return Capsule.IsValid(); }

	virtual bool GetIsGrounded() const override { return bGrounded; }
	virtual int32 GetWallNormalX() const override;
	virtual FVector2D GetWallDirection() const override { return WallDirection; }

	virtual FVector GetPositionMetres() const override;
	virtual void SetPositionMetres(const FVector& NewPositionMetres) override;

	virtual FMomentumContact Move(const FVector2D& PlanarDeltaMetres, float VerticalDeltaMetres) override;
	virtual bool TryCornerNudge(float MaxUpDistanceMetres) override;
	virtual bool IsOnMovingPlatform() const override { return bCarried; }

	/** Moves with the surface underneath. Call once per frame before ticking. */
	void CarryWithGround();

	/** Changes the capsule's height, keeping its feet where they are. Returns false if there is no room to grow. */
	bool SetHalfHeightCm(float NewHalfHeightCm);

	float GetGroundProbeDistanceCm() const { return GroundProbeDistanceCm; }
	float GetCapsuleHalfHeightCm() const { return CapsuleHalfHeightCm; }
	float GetCapsuleRadiusCm() const { return CapsuleRadiusCm; }
	FVector GetCapsuleCenterCm() const;

private:
	bool BlockingProbe(const FVector& Start, const FVector& End, const FCollisionShape& Shape, FHitResult& OutHit) const;
	FCollisionShape CapsuleShape() const;
	void UpdateProbes();
	void ProbeGround();
	void ProbeWalls();

	bool MovePlanar(const FVector& Delta, bool bOnGround, FHitResult& OutHit);
	bool StepUp(const FVector& Delta);
	void SnapToGround(float PlanarDistance);

	TWeakObjectPtr<UCapsuleComponent> Capsule;
	const FMomentumParams* Params = nullptr;
	FCollisionQueryParams QueryParams;

	bool bGrounded = false;
	bool bCarried = false;
	FVector2D WallDirection = FVector2D::ZeroVector;

	/** Part of the last planar move that geometry refused. */
	FVector BlockedDeltaCm = FVector::ZeroVector;

	TWeakObjectPtr<UPrimitiveComponent> Ground;
	FTransform LastGroundTransform = FTransform::Identity;

	float GroundProbeDistanceCm = 2.0f;
	float WallProbeDistanceCm = 6.0f;
	float CapsuleRadiusCm = 34.0f;
	float CapsuleHalfHeightCm = 88.0f;
};
