using UnrealBuildTool;

public class HtnGraph : ModuleRules
{
	public HtnGraph(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		IWYUSupport = IWYUSupport.Full;
		PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "HtnGraphCore" });
	}
}
