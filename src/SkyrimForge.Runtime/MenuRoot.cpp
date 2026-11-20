// CommonLib declares the root field under #ifndef SKYRIM_CROSS_VR, so only the accessors reach it.
#include "Shared.h"

SF_EXPORT void SF_TutorialMenu_SetRoot(RE::TutorialMenu* self, const RE::GFxValue* root)
{
	self->SetRoot(*root);
}

SF_EXPORT void SF_KinectMenu_SetRoot(RE::KinectMenu* self, const RE::GFxValue* root)
{
	self->SetRoot(*root);
}
