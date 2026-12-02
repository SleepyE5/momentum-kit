// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "Modules/ModuleManager.h"

class FMomentumKitTestsModule : public IModuleInterface
{
public:
	virtual void StartupModule() override
	{
	}

	virtual void ShutdownModule() override
	{
	}
};

// UBT requires a module implementation in every configuration.
IMPLEMENT_MODULE(FMomentumKitTestsModule, MomentumKitTests)
