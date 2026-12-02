// Copyright Enrico Sgiarovello. Licensed under the MIT license.

using UnrealBuildTool;

public class MomentumKitTests : ModuleRules
{
	public MomentumKitTests(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = ModuleRules.PCHUsageMode.UseExplicitOrSharedPCHs;

		PublicDependencyModuleNames.AddRange(
			new string[]
			{
				"MomentumKitRuntime",
				"MomentumKitSamples"
			}
		);

		PrivateDependencyModuleNames.AddRange(
			new string[]
			{
				"Core",
				"CoreUObject",
				"Engine"
			}
		);
	}
}
