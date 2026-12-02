// Copyright Enrico Sgiarovello. Licensed under the MIT license.

using UnrealBuildTool;

public class MomentumKitSamples : ModuleRules
{
	public MomentumKitSamples(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = ModuleRules.PCHUsageMode.UseExplicitOrSharedPCHs;

		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "MomentumKitRuntime" });
	}
}
