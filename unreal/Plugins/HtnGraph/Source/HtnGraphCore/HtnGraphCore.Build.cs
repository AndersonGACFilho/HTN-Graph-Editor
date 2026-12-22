using UnrealBuildTool;

public class HtnGraphCore : ModuleRules
{
	public HtnGraphCore(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new[] { "Core" });
	}
}
