// CommonLib declares the root field under #ifndef SKYRIM_CROSS_VR, so only the accessors reach it.
// Each getter fills a caller's GFxValue, since a returned object-typed GFxValue takes a reference nothing managed releases.
#include "Shared.h"

SF_EXPORT void SF_TutorialMenu_GetRoot(const RE::TutorialMenu* self, RE::GFxValue* destination)
{
	*destination = self->GetRoot();
}

SF_EXPORT void SF_TutorialMenu_SetRoot(RE::TutorialMenu* self, const RE::GFxValue* root)
{
	self->SetRoot(*root);
}

SF_EXPORT void SF_KinectMenu_GetRoot(const RE::KinectMenu* self, RE::GFxValue* destination)
{
	*destination = self->GetRoot();
}

SF_EXPORT void SF_KinectMenu_SetRoot(RE::KinectMenu* self, const RE::GFxValue* root)
{
	self->SetRoot(*root);
}
