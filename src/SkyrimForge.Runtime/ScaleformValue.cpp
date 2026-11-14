// Each export passes the game a temporary GFxValue built by CommonLib's constructor for bool, double, or const char*, as a C++ plugin's implicit conversion does.
// The movie copies a string's text when the value is stored, so the text need not outlive the call.
#include "Shared.h"

SF_EXPORT bool SF_GFxValue_SetMemberBoolean(RE::GFxValue* self, const char* name, bool value)
{
	return self->SetMember(name, RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_SetMemberNumber(RE::GFxValue* self, const char* name, double value)
{
	return self->SetMember(name, RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_SetMemberString(RE::GFxValue* self, const char* name, const char* value)
{
	return self->SetMember(name, RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_PushBackBoolean(RE::GFxValue* self, bool value)
{
	return self->PushBack(RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_PushBackNumber(RE::GFxValue* self, double value)
{
	return self->PushBack(RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_PushBackString(RE::GFxValue* self, const char* value)
{
	return self->PushBack(RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_SetElementBoolean(RE::GFxValue* self, std::uint32_t index, bool value)
{
	return self->SetElement(index, RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_SetElementNumber(RE::GFxValue* self, std::uint32_t index, double value)
{
	return self->SetElement(index, RE::GFxValue(value));
}

SF_EXPORT bool SF_GFxValue_SetElementString(RE::GFxValue* self, std::uint32_t index, const char* value)
{
	return self->SetElement(index, RE::GFxValue(value));
}
