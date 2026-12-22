using UnrealBuildTool;

public class HtnGraphCore : ModuleRules
{
	public HtnGraphCore(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		IWYUSupport = IWYUSupport.Full;
		PublicDependencyModuleNames.AddRange(new[] { "Core" });
	}
}
