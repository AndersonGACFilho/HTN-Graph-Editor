using UnrealBuildTool;

public class HtnGraphCore : ModuleRules
{
	public HtnGraphCore(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		IWYUSupport = IWYUSupport.Full;
		CppStandard = CppStandardVersion.Cpp20;
		PublicDependencyModuleNames.AddRange(new[] { "Core" });
		// The native core (htn/*.hpp): private, so no header outside this module sees a core header.
		PrivateDependencyModuleNames.AddRange(new[] { "HtnGraphNative" });
	}
}
