using System.IO;
using UnrealBuildTool;

// The native C++ core (native/core) compiled by UBT. Public/ and Private/ are a copy made by
// unreal/Tools/sync_native.py: never edit them here; change native/core and run the script.
public class HtnGraphNative : ModuleRules
{
	public HtnGraphNative(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.NoPCHs;
		// The core's .cpp files have internal-linkage helpers with the same names; a unity build would merge them.
		bUseUnity = false;
		bUseRTTI = false;
		bEnableExceptions = false;
		CppStandard = CppStandardVersion.Cpp20;
		IWYUSupport = IWYUSupport.Full;
		// UBT's default warnings (shadowing, -Wundef, unreachable code) are errors with the Latest build
		// settings; the implicit-conversion checks are off by default, so they are turned on here too.
		CppCompileWarningSettings.UnsafeTypeCastWarningLevel = WarningLevel.Error;
		// Standard C++ only: the core includes no engine header and has no IMPLEMENT_MODULE, so the
		// module is a link dependency of HtnGraphCore and is not listed in HtnGraph.uplugin.
		bRequiresImplementModule = false;
		// Core is linked only for the operator new/delete that UBT adds to every module binary
		// (PerModuleInline): memory the core allocates is then freed by the engine allocator that
		// HtnGraphCore uses, across the module boundary.
		PrivateDependencyModuleNames.Add("Core");
		PublicIncludePaths.Add(Path.Combine(ModuleDirectory, "Public"));
		// In modular builds the core is a shared library of its own: its C++ API (htn/api.hpp) is
		// exported here and imported by HtnGraphCore. Monolithic builds link it statically.
		if (Target.LinkType == TargetLinkType.Modular)
		{
			PrivateDefinitions.Add("HTN_CORE_BUILD_SHARED=1");
			PublicDefinitions.Add("HTN_CORE_USE_SHARED=1");
		}
	}
}
