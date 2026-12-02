// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "Logging/LogMacros.h"
#include "Modules/ModuleManager.h"

DECLARE_LOG_CATEGORY_EXTERN(LogMomentumKit, Log, All);

class FMomentumKitRuntimeModule : public IModuleInterface
{
public:
	virtual void StartupModule() override;

	virtual void ShutdownModule() override;
};
