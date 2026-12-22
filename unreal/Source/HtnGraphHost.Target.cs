using UnrealBuildTool;

public class HtnGraphHostTarget : TargetRules
{
	public HtnGraphHostTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("HtnGraphHost");
	}
}
