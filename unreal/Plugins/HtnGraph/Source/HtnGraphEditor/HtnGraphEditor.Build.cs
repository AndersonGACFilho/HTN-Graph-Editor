using UnrealBuildTool;

public class HtnGraphEditor : ModuleRules
{
	public HtnGraphEditor(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		IWYUSupport = IWYUSupport.Full;
		PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "HtnGraphCore", "HtnGraph" });
		PrivateDependencyModuleNames.AddRange(new[] { "UnrealEd", "Slate", "SlateCore" });
	}
}
