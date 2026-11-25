#include "Shared.h"
#include <memory>

namespace
{
	void (*g_releaseCallback)(std::int32_t token) = nullptr;
}

SF_ManagedCallback::~SF_ManagedCallback()
{
	g_releaseCallback(token);
}

SF_EXPORT void SF_Callbacks_SetRelease(void (*release)(std::int32_t token))
{
	g_releaseCallback = release;
}

// The managed side deletes the returned reference after the call returns or throws, so the registration is released even if the shim never runs.
SF_EXPORT std::shared_ptr<SF_ManagedCallback>* SF_Callbacks_Create(std::int32_t token)
{
	return new std::shared_ptr<SF_ManagedCallback>(std::make_shared<SF_ManagedCallback>(token));
}

SF_EXPORT void SF_Callbacks_Release(std::shared_ptr<SF_ManagedCallback>* callback)
{
	delete callback;
}
