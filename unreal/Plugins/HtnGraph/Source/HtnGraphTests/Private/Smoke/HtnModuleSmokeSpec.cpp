#include "Misc/AutomationTest.h"
#include "Modules/ModuleManager.h"

BEGIN_DEFINE_SPEC(FHtnModuleSmokeSpec, "HtnGraph.Smoke", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnModuleSmokeSpec)

void FHtnModuleSmokeSpec::Define()
{
	It(TEXT("CoreModule_AfterStartup_IsLoaded"), [this]()
	{
		TestTrue(TEXT("HtnGraphCore is loaded"), FModuleManager::Get().IsModuleLoaded(TEXT("HtnGraphCore")));
	});

	It(TEXT("RuntimeModule_AfterStartup_IsLoaded"), [this]()
	{
		TestTrue(TEXT("HtnGraph is loaded"), FModuleManager::Get().IsModuleLoaded(TEXT("HtnGraph")));
	});

	It(TEXT("EditorModule_AfterStartup_IsLoaded"), [this]()
	{
		TestTrue(TEXT("HtnGraphEditor is loaded"), FModuleManager::Get().IsModuleLoaded(TEXT("HtnGraphEditor")));
	});
}
