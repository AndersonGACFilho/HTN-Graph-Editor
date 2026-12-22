using UnrealBuildTool;

public class HtnGraphTests : ModuleRules
{
	public HtnGraphTests(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		IWYUSupport = IWYUSupport.Full;
		PrivateDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "HtnGraphCore", "HtnGraph", "HtnGraphEditor", "Json" });
	}
}
