using UnrealBuildTool;

public class HtnGraphHostEditorTarget : TargetRules
{
	public HtnGraphHostEditorTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("HtnGraphHost");
	}
}
