using UnrealBuildTool;

public class HtnGraph : ModuleRules
{
	public HtnGraph(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "HtnGraphCore" });
	}
}
