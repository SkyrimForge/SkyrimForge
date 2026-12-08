// CommonLib constructs IFunctionArguments only through a variadic template.
// An object is bound once the function is known, since its class depends on the declared parameter.
#include "Shared.h"
#include <algorithm>
#include <cstdint>
#include <cstring>
#include <deque>
#include <span>
#include <vector>
namespace
{
	enum class PendingBinding
	{
		Nothing,
		Object,
		ObjectArray
	};
	// An object is a form, a quest alias, or an active magic effect.
	struct Argument
	{
		RE::BSScript::Variable value;
		PendingBinding pendingBinding = PendingBinding::Nothing;
		std::vector<const void*> objects;
		std::vector<std::int32_t> typeIds;
	};
	// A deque, since managed code receives the address of each Variable.
	class SuppliedArguments : public RE::BSScript::IFunctionArguments
	{
	public:
		bool operator()(RE::BSScrapArray<RE::BSScript::Variable>& a_dst) const override
		{
			a_dst.resize(static_cast<std::uint32_t>(arguments.size()));
			for (std::size_t i = 0; i < arguments.size(); ++i)
			{
				a_dst[i] = arguments[i].value;
			}
			return true;
		}
		std::deque<Argument> arguments;
	};
	SuppliedArguments* AsArgumentList(RE::BSScript::IFunctionArguments* args)
	{
		return static_cast<SuppliedArguments*>(args);
	}
	// For a script class, classId is the nearest game class it extends, and resolved stays false, since an object written under that class binds as the game's class.
	// Zero is the type ID of Form.
	// Separate from its __try callers, since GetName returns a BSFixedString, which needs destruction.
	void ReadDeclaredClass(RE::BSScript::Internal::VirtualMachine* machine,
		const RE::BSScript::TypeInfo& declaredType, std::int32_t* classId, bool* resolved)
	{
		if (!declaredType.IsObject() && !declaredType.IsObjectArray())
		{
			return;
		}
		// An object's raw type is its class pointer, plus one for an array. Raw values below kArraysEnd are the plain types.
		std::size_t rawType = static_cast<std::size_t>(declaredType.GetRawType());
		if (rawType < static_cast<std::size_t>(RE::BSScript::TypeInfo::RawType::kArraysEnd))
		{
			return;
		}
		RE::BSScript::ObjectTypeInfo* scriptClass =
			reinterpret_cast<RE::BSScript::ObjectTypeInfo*>(rawType & ~static_cast<std::size_t>(1));
		for (RE::BSScript::ObjectTypeInfo* type = scriptClass; type != nullptr; type = type->GetParent())
		{
			RE::VMTypeID typeId = 0;
			if (machine->GetTypeIDForScriptObject(type->GetName(), typeId))
			{
				*classId = static_cast<std::int32_t>(typeId);
				*resolved = type == scriptClass;
				return;
			}
		}
	}
	// Separate from TryReadReturnedClass, since GetReturnType returns a TypeInfo by value. A script class that extends none of the game's classes leaves zero, which is Form.
	void ReadReturnedClass(RE::BSScript::Internal::VirtualMachine* machine,
		RE::BSScript::IFunction* function, std::int32_t* classId)
	{
		bool resolved = false;
		ReadDeclaredClass(machine, function->GetReturnType(), classId, &resolved);
	}
	// The read treats a type ID as a pointer, so it runs under __try. 1 is EXCEPTION_EXECUTE_HANDLER.
	bool TryReadReturnedClass(RE::BSScript::Internal::VirtualMachine* machine,
		RE::BSScript::IFunction* function, std::int32_t* classId)
	{
		__try
		{
			ReadReturnedClass(machine, function, classId);
			return true;
		}
		__except (1)
		{
			return false;
		}
	}
	// For an object with no handle, such as an active magic effect with a UsUniqueID of 0, PackHandle binds a new script object that is not None, so None is written.
	// SetNone writes the type kNone, and Papyrus then stores None in place of any object later assigned to the variable, so None is written with the class's type.
	void PackObject(RE::BSScript::Variable* variable, const void* object, std::int32_t typeId)
	{
		RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
		RE::BSScript::IObjectHandlePolicy* policy = machine != nullptr ? machine->GetObjectHandlePolicy() : nullptr;
		if (object != nullptr && (policy == nullptr || policy->GetHandleForObject(static_cast<RE::VMTypeID>(typeId), object) != policy->EmptyHandle()))
		{
			RE::BSScript::PackHandle(variable, object, static_cast<RE::VMTypeID>(typeId));
			return;
		}
		RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
		if (machine != nullptr && machine->GetScriptObjectType(static_cast<RE::VMTypeID>(typeId), type) && type)
		{
			*variable = RE::BSScript::Variable(RE::BSScript::TypeInfo(type->GetRawType()));
			return;
		}
		variable->SetNone();
	}
	// An unlinked type is skipped, since its function tables are not yet valid.
	RE::BSScript::IFunction* FindFunction(RE::BSScript::ObjectTypeInfo* objectType, const char* name)
	{
		for (RE::BSScript::ObjectTypeInfo* type = objectType; type != nullptr; type = type->GetParent())
		{
			if (RE::BSScript::IFunction* function = type->IsLinked() ? SF_Papyrus_FindFunction(*type, name) : nullptr)
			{
				return function;
			}
		}
		return nullptr;
	}
}
RE::BSScript::IFunction* SF_Papyrus_FindFunction(RE::BSScript::ObjectTypeInfo& type, const char* name)
{
	const auto named = [name](const auto& entry) { return entry.func && _stricmp(entry.func->GetName().c_str(), name) == 0; };
	const std::span globals{ type.GetGlobalFuncIter(), type.GetNumGlobalFuncs() };
	if (const auto global = std::ranges::find_if(globals, named); global != globals.end())
	{
		return global->func.get();
	}
	const std::span members{ type.GetMemberFuncIter(), type.GetNumMemberFuncs() };
	const auto member = std::ranges::find_if(members, named);
	return member != members.end() ? member->func.get() : nullptr;
}
// After a script fails to load, a lookup of its name returns a type that is not validly linked.
bool SF_Papyrus_FindScriptType(RE::BSScript::Internal::VirtualMachine* machine, const char* className,
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo>& type)
{
	return machine->GetScriptObjectType(className, type) && type && type->IsLinkedValid();
}
bool SF_Papyrus_DeclaredClassSafely(RE::BSScript::Internal::VirtualMachine* machine,
	const RE::BSScript::TypeInfo& declaredType, std::int32_t* classId, bool* resolved)
{
	__try
	{
		ReadDeclaredClass(machine, declaredType, classId, resolved);
		return true;
	}
	__except (1)
	{
		return false;
	}
}
// The dispatch is asynchronous and the VM does not delete the list, so ManagedCallback's destructor deletes it.
SF_EXPORT RE::BSScript::IFunctionArguments* SF_Papyrus_BeginArguments()
{
	return new SuppliedArguments();
}
SF_EXPORT void SF_Papyrus_DeleteArguments(RE::BSScript::IFunctionArguments* args)
{
	delete args;
}
SF_EXPORT RE::BSScript::Variable* SF_Papyrus_AppendArgument(
	RE::BSScript::IFunctionArguments* args)
{
	return &AsArgumentList(args)->arguments.emplace_back().value;
}
// The Variable stays None until SF_Papyrus_BindArgumentsFor binds the object to the declared class.
SF_EXPORT void SF_Papyrus_AppendObject(RE::BSScript::IFunctionArguments* args,
	const void* object, std::int32_t typeId)
{
	AsArgumentList(args)->arguments.push_back({ .pendingBinding = PendingBinding::Object, .objects = { object }, .typeIds = { typeId } });
}
// SF_Papyrus_BindArgumentsFor allocates the array, since CreateArray requires the declared element class.
SF_EXPORT void SF_Papyrus_AppendObjectArray(RE::BSScript::IFunctionArguments* args,
	const void* const* objects, const std::int32_t* typeIds, std::int32_t count)
{
	AsArgumentList(args)->arguments.push_back({ .pendingBinding = PendingBinding::ObjectArray, .objects = std::vector<const void*>(objects, objects + count),
		.typeIds = std::vector<std::int32_t>(typeIds, typeIds + count) });
}
// Whether an object of the class typeId identifies can be stored where declaredTypeId is declared. The handle policy reads the object as the declared class,
// so an alias or an active magic effect fits only its own class, and either kind of alias also fits Alias. A form fits any form class.
SF_EXPORT bool SF_Papyrus_FitsClass(std::int32_t typeId, std::int32_t declaredTypeId)
{
	constexpr auto formTypeCount = static_cast<std::int32_t>(RE::FormType::Max);
	if (declaredTypeId < formTypeCount)
	{
		return typeId < formTypeCount;
	}
	if (declaredTypeId == static_cast<std::int32_t>(RE::BGSBaseAlias::VMTYPEID))
	{
		return typeId == static_cast<std::int32_t>(RE::BGSRefAlias::VMTYPEID) || typeId == static_cast<std::int32_t>(RE::BGSLocAlias::VMTYPEID) || typeId == declaredTypeId;
	}
	return typeId == declaredTypeId;
}
// An object bound to any other class makes the VM accept the dispatch, skip the function, and return None.
// The function is looked up first, since dispatching an unresolvable name crashes the VM.
SF_EXPORT std::int32_t SF_Papyrus_BindArgumentsFor(
	RE::BSScript::IFunctionArguments* args, const char* className, const char* functionName,
	std::int32_t* declaredCount, std::int32_t* returnObjectType)
{
	*declaredCount = 0;
	*returnObjectType = 0;
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr || functionName == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	if (!SF_Papyrus_FindScriptType(machine, className, type))
	{
		return 2;
	}
	RE::BSScript::IFunction* function = FindFunction(type.get(), functionName);
	if (function == nullptr)
	{
		return 3;
	}
	SuppliedArguments* argumentList = AsArgumentList(args);
	*declaredCount = static_cast<std::int32_t>(function->GetParamCount());
	if (!TryReadReturnedClass(machine, function, returnObjectType))
	{
		*returnObjectType = -1;
	}
	if (function->GetParamCount() != argumentList->arguments.size())
	{
		return 4;
	}
	for (std::uint32_t i = 0; i < function->GetParamCount(); ++i)
	{
		RE::BSFixedString parameterName;
		RE::BSScript::TypeInfo declaredType;
		function->GetParam(i, parameterName, declaredType);
		Argument& argument = argumentList->arguments[i];
		if (argument.pendingBinding == PendingBinding::Nothing)
		{
			// The VM accepts a scalar for an object parameter and skips the function. Number types are not checked, since the VM may coerce between them.
			if (declaredType.IsObject()
				&& (argument.value.IsInt() || argument.value.IsFloat() || argument.value.IsBool()
					|| argument.value.IsString()))
			{
				return 7;
			}
			continue;
		}
		std::int32_t id = 0;
		bool resolved = false;
		if (!SF_Papyrus_DeclaredClassSafely(machine, declaredType, &id, &resolved))
		{
			return 8;
		}
		const bool array = argument.pendingBinding == PendingBinding::ObjectArray;
		if (array ? !declaredType.IsObjectArray() : !declaredType.IsObject())
		{
			return array ? 9 : 6;
		}
		std::uint32_t failedIndex = 0;
		if (const std::int32_t status = SF_Papyrus_WriteObjects(argument.value, declaredType, id, resolved, argument.objects.data(), argument.typeIds.data(),
			static_cast<std::uint32_t>(argument.objects.size()), &failedIndex); status != 0)
		{
			return status;
		}
	}
	return 0;
}
std::int32_t SF_Papyrus_WriteObjects(RE::BSScript::Variable& variable, const RE::BSScript::TypeInfo& declaredType, std::int32_t classId, bool gameClass,
	const void* const* objects, const std::int32_t* typeIds, std::uint32_t count, std::uint32_t* failedIndex)
{
	*failedIndex = 0;
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	RE::BSScript::ObjectTypeInfo* scriptClass = declaredType.GetTypeInfo();
	if (!gameClass && scriptClass == nullptr)
	{
		return 5;
	}
	std::vector<RE::BSTSmartPointer<RE::BSScript::Object>> instances(count);
	for (std::uint32_t i = 0; i < count; ++i)
	{
		const bool fits = objects[i] == nullptr || (gameClass ? SF_Papyrus_FitsClass(typeIds[i], classId)
			: SF_Papyrus_FindBoundObject(machine, objects[i], typeIds[i], scriptClass->GetName(), instances[i]) && instances[i]);
		if (!fits)
		{
			*failedIndex = i;
			return gameClass ? 11 : 12;
		}
	}
	// A null object of a script's class is written as a None of that class, as PackObject writes it for a game class.
	const auto write = [&](RE::BSScript::Variable& destination, std::uint32_t i)
	{
		if (gameClass)
		{
			PackObject(&destination, objects[i], classId);
		}
		else if (instances[i])
		{
			destination.SetObject(instances[i], scriptClass->GetRawType());
		}
		else
		{
			destination = RE::BSScript::Variable(RE::BSScript::TypeInfo(scriptClass->GetRawType()));
		}
	};
	if (!declaredType.IsObjectArray())
	{
		write(variable, 0);
		return 0;
	}
	RE::BSTSmartPointer<RE::BSScript::Array> array;
	if (!machine->CreateArray(declaredType, count, array) || !array || array->size() != count)
	{
		return 10;
	}
	for (std::uint32_t i = 0; i < count; ++i)
	{
		write((*array)[i], i);
	}
	variable.SetArray(array);
	return 0;
}
SF_EXPORT void SF_Papyrus_SetVariableObject(RE::BSScript::Variable* variable,
	const void* papyrusObject, std::int32_t typeId)
{
	PackObject(variable, papyrusObject, typeId);
}
