// The movie copies a string's text when the value is stored or passed, so the text need not outlive the call.
#include "Shared.h"

#include <cstring>
#include <vector>

namespace
{
	// The kinds ScaleformArgument.Kind lists, in the same order.
	enum class ArgumentKind : std::uint32_t
	{
		kBoolean,
		kNumber,
		kString,
		kValue
	};

	std::vector<RE::GFxValue> ToArguments(const std::uint32_t* kinds, const double* numbers, const char* const* texts, RE::GFxValue* const* values, std::int32_t count)
	{
		std::vector<RE::GFxValue> arguments;
		arguments.reserve(count);
		for (std::int32_t i = 0; i < count; ++i)
		{
			switch (static_cast<ArgumentKind>(kinds[i]))
			{
			case ArgumentKind::kBoolean:
				arguments.emplace_back(numbers[i] != 0);
				break;
			case ArgumentKind::kNumber:
				arguments.emplace_back(numbers[i]);
				break;
			case ArgumentKind::kString:
				arguments.emplace_back(texts[i]);
				break;
			case ArgumentKind::kValue:
				arguments.push_back(*values[i]);
				break;
			}
		}
		return arguments;
	}
}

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

SF_EXPORT bool SF_GFxValue_GetMemberBoolean(RE::GFxValue* self, const char* name, bool* value)
{
	RE::GFxValue member;
	if (!self->GetMember(name, &member) || !member.IsBool())
	{
		return false;
	}
	*value = member.GetBool();
	return true;
}

SF_EXPORT bool SF_GFxValue_GetMemberNumber(RE::GFxValue* self, const char* name, double* value)
{
	RE::GFxValue member;
	if (!self->GetMember(name, &member) || !member.IsNumber())
	{
		return false;
	}
	*value = member.GetNumber();
	return true;
}

// A property's getter can return a String that only the local GFxValue references, so the text is copied before that value is destroyed.
SF_EXPORT std::int32_t SF_GFxValue_GetMemberString(RE::GFxValue* self, const char* name, char* buffer, std::int32_t capacity)
{
	RE::GFxValue member;
	if (!self->GetMember(name, &member) || !member.IsString())
	{
		return -1;
	}
	const char* text = member.GetString();
	const auto total = static_cast<std::int32_t>(std::strlen(text));
	if (total > 0 && total <= capacity)
	{
		std::memcpy(buffer, text, static_cast<std::size_t>(total));
	}
	return total;
}

SF_EXPORT bool SF_GFxValue_InvokeArguments(RE::GFxValue* self, const char* name, RE::GFxValue* result, const std::uint32_t* kinds, const double* numbers, const char* const* texts,
	RE::GFxValue* const* values, std::int32_t count)
{
	std::vector<RE::GFxValue> arguments = ToArguments(kinds, numbers, texts, values, count);
	return self->Invoke(name, result, arguments.data(), arguments.size());
}

SF_EXPORT bool SF_GFxMovie_InvokeArguments(RE::GFxMovie* self, const char* name, RE::GFxValue* result, const std::uint32_t* kinds, const double* numbers, const char* const* texts,
	RE::GFxValue* const* values, std::int32_t count)
{
	std::vector<RE::GFxValue> arguments = ToArguments(kinds, numbers, texts, values, count);
	return self->Invoke(name, result, arguments.data(), static_cast<std::uint32_t>(arguments.size()));
}
