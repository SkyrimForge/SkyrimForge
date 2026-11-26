#include "Shared.h"
#include <cstdint>
namespace
{
	// autoVarIndex indexes the object's entire variable array, although Object::GetVariable adds a base class's count.
	const RE::BSScript::PropertyTypeInfo* FindProperty(RE::BSScript::ObjectTypeInfo* objectType, const char* name)
	{
		for (RE::BSScript::ObjectTypeInfo* type = objectType; type != nullptr; type = type->GetParent())
		{
			if (!type->IsLinked())
			{
				continue;
			}
			const RE::BSScript::ObjectTypeInfo::PropertyInfo* properties = type->GetPropertyIter();
			for (std::uint32_t i = 0; properties != nullptr && i < type->GetNumProperties(); ++i)
			{
				if (_stricmp(properties[i].name.c_str(), name) == 0)
				{
					return &properties[i].info;
				}
			}
		}
		return nullptr;
	}
	// Status 5 is a class with no type ID, such as a script's, which leaves zero, the ID of Form.
	// The property is set for statuses 0, 5, and 6, and must be read before the type pointer is released.
	std::int32_t FindDeclaredProperty(const char* className, const char* propertyName, RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo>& type,
		const RE::BSScript::PropertyTypeInfo*& property, std::int32_t& typeId)
	{
		typeId = 0;
		RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
		if (machine == nullptr || className == nullptr || propertyName == nullptr)
		{
			return 1;
		}
		if (!SF_Papyrus_FindScriptType(machine, className, type))
		{
			return 2;
		}
		property = FindProperty(type.get(), propertyName);
		if (property == nullptr)
		{
			return 3;
		}
		bool resolved = false;
		if (!SF_Papyrus_DeclaredClassSafely(machine, property->type, &typeId, &resolved))
		{
			return 6;
		}
		return (property->type.IsObject() || property->type.IsObjectArray()) && !resolved ? 5 : 0;
	}
	// receiverTypeId identifies the receiver's own class. For a form it is the runtime form type.
	bool FindBoundObject(RE::BSScript::Internal::VirtualMachine* machine, const void* receiver, std::int32_t receiverTypeId,
		const char* className, RE::BSTSmartPointer<RE::BSScript::Object>& out)
	{
		RE::BSScript::IObjectHandlePolicy* policy = machine->GetObjectHandlePolicy();
		if (policy == nullptr || receiver == nullptr)
		{
			return false;
		}
		RE::VMHandle handle = policy->GetHandleForObject(static_cast<RE::VMTypeID>(receiverTypeId), receiver);
		return handle != policy->EmptyHandle() && machine->FindBoundObject(handle, className, out);
	}
	// Returns 0 for an auto property of the bound object, 1 for a null name or no VM, 2 for no bound object, 3 for no such property, and 4 for a property that is not auto.
	std::int32_t FindAutoProperty(const void* receiver, std::int32_t receiverTypeId, const char* className, const char* propertyName,
		RE::BSTSmartPointer<RE::BSScript::Object>& object, const RE::BSScript::PropertyTypeInfo*& property)
	{
		RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
		if (machine == nullptr || className == nullptr || propertyName == nullptr)
		{
			return 1;
		}
		if (!FindBoundObject(machine, receiver, receiverTypeId, className, object) || !object)
		{
			return 2;
		}
		property = FindProperty(object->GetTypeInfo(), propertyName);
		if (property == nullptr)
		{
			return 3;
		}
		return property->autoVarIndex == static_cast<std::uint32_t>(-1) ? 4 : 0;
	}
}
SF_EXPORT std::int32_t SF_Papyrus_BindScript(const void* receiver, std::int32_t receiverTypeId,
	const char* className)
{
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr)
	{
		return 1;
	}
	RE::BSScript::IObjectHandlePolicy* policy = machine->GetObjectHandlePolicy();
	if (policy == nullptr)
	{
		return 1;
	}
	if (receiver == nullptr)
	{
		return 2;
	}
	RE::VMHandle handle = policy->GetHandleForObject(static_cast<RE::VMTypeID>(receiverTypeId), receiver);
	if (handle == policy->EmptyHandle())
	{
		return 2;
	}
	// Resolved first, so FindBoundObject, TypeCanBeBound, and CreateObject never receive an unknown class.
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	if (!SF_Papyrus_FindScriptType(machine, className, type))
	{
		return 3;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	if (machine->FindBoundObject(handle, className, object) && object)
	{
		return 0;
	}
	if (!machine->TypeCanBeBound(className, handle))
	{
		return 6;
	}
	if (!machine->CreateObject(className, object) || !object)
	{
		return 4;
	}
	// InitObjectProperties with null property data dereferences null and ends the process. The VM raises OnInit without it.
	machine->BindObject(object, handle, false);
	RE::BSTSmartPointer<RE::BSScript::Object> scriptObject;
	return machine->FindBoundObject(handle, className, scriptObject) && scriptObject ? 0 : 5;
}
SF_EXPORT std::int32_t SF_Papyrus_HasBoundObject(const void* receiver, std::int32_t receiverTypeId,
	const char* className)
{
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	return FindBoundObject(machine, receiver, receiverTypeId, className, object) && object ? 0 : 2;
}
// The returned pointer is valid while the object is bound.
SF_EXPORT std::int32_t SF_Papyrus_PropertySlot(const void* receiver, std::int32_t receiverTypeId,
	const char* className, const char* propertyName, RE::BSScript::Variable** variable)
{
	*variable = nullptr;
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	if (const std::int32_t error = FindAutoProperty(receiver, receiverTypeId, className, propertyName, object, property); error != 0)
	{
		return error;
	}
	// autoVarIndex is read from a .pex that can be older than the code reading it.
	if (property->autoVarIndex >= object->GetTypeInfo()->GetTotalNumVariables())
	{
		return 5;
	}
	*variable = &object->variables[property->autoVarIndex];
	return 0;
}
// Writes a None array of the declared type, as the VM does for an assignment of None. SetNone would write the plain None type.
SF_EXPORT std::int32_t SF_Papyrus_ClearPropertyArray(const void* receiver, std::int32_t receiverTypeId,
	const char* className, const char* propertyName)
{
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	if (const std::int32_t error = FindAutoProperty(receiver, receiverTypeId, className, propertyName, object, property); error != 0)
	{
		return error;
	}
	if (!property->type.IsArray())
	{
		return 6;
	}
	if (property->autoVarIndex >= object->GetTypeInfo()->GetTotalNumVariables())
	{
		return 5;
	}
	object->variables[property->autoVarIndex] = RE::BSScript::Variable(property->type);
	return 0;
}
SF_EXPORT std::int32_t SF_Papyrus_PropertyType(const char* className,
	const char* propertyName, RE::BSScript::TypeInfo::RawType* rawType, std::int32_t* typeId)
{
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	const std::int32_t status = FindDeclaredProperty(className, propertyName, type, property, *typeId);
	*rawType = property != nullptr ? property->type.GetUnmangledRawType() : RE::BSScript::TypeInfo::RawType::kNone;
	return status;
}
// Writes the instance of the property's declared script class that is bound to object, or None for a null object.
// PackHandle looks the object up by the nearest game class instead, which finds any script bound to the object that extends that class.
// Returns 0, 1 for a property that does not declare a script's class, and 2 for an object with no instance of that class bound to it.
SF_EXPORT std::int32_t SF_Papyrus_SetVariableScriptObject(RE::BSScript::Variable* variable, const char* className, const char* propertyName,
	const void* object, std::int32_t typeId)
{
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	std::int32_t declaredClass = 0;
	// Status 5 also covers an object type with no class, for which GetTypeInfo returns null.
	RE::BSScript::ObjectTypeInfo* scriptClass = FindDeclaredProperty(className, propertyName, type, property, declaredClass) == 5 && property->type.IsObject()
		? property->type.GetTypeInfo() : nullptr;
	if (scriptClass == nullptr)
	{
		return 1;
	}
	if (object == nullptr)
	{
		variable->SetNone();
		return 0;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> instance;
	if (!FindBoundObject(RE::BSScript::Internal::VirtualMachine::GetSingleton(), object, typeId, scriptClass->GetName(), instance) || !instance)
	{
		return 2;
	}
	variable->SetObject(instance, scriptClass->GetRawType());
	return 0;
}
SF_EXPORT std::int32_t SF_Papyrus_PropertyArray(const char* className,
	const char* propertyName, RE::BSScript::Variable* variable, std::uint32_t size,
	RE::BSScript::Array** array, std::int32_t* elementType)
{
	*array = nullptr;
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	const std::int32_t status = FindDeclaredProperty(className, propertyName, type, property, *elementType);
	if (property != nullptr && !property->type.IsArray())
	{
		return 4;
	}
	if (status != 0)
	{
		return status;
	}
	// A Papyrus array stores at most 128 entries.
	RE::BSTSmartPointer<RE::BSScript::Array> allocatedArray;
	if (!RE::BSScript::Internal::VirtualMachine::GetSingleton()->CreateArray(property->type, size, allocatedArray) || !allocatedArray
		|| allocatedArray->size() != size)
	{
		return 7;
	}
	// SetArray gives the Variable its own reference, so the returned array outlives this call.
	variable->SetArray(allocatedArray);
	*array = allocatedArray.get();
	return 0;
}
SF_EXPORT std::int32_t SF_Papyrus_GetPropertyIntoCallback(const void* receiver, std::int32_t receiverTypeId,
	const char* className, const char* propertyName, RE::BSScript::IStackCallbackFunctor* callback)
{
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr || propertyName == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	if (!FindBoundObject(machine, receiver, receiverTypeId, className, object) || !object)
	{
		return 2;
	}
	return SF_Repair_BSScript__IVirtualMachine_GetPropertyValue(machine, object.get(), propertyName, callback) ? 0 : 3;
}
// The VM copies the value during this call and releases the callback as it returns, before the setter runs.
SF_EXPORT std::int32_t SF_Papyrus_SetPropertyIntoCallback(const void* receiver, std::int32_t receiverTypeId,
	const char* className, const char* propertyName, RE::BSScript::Variable* value,
	RE::BSScript::IStackCallbackFunctor* callback)
{
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr || propertyName == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	if (!FindBoundObject(machine, receiver, receiverTypeId, className, object) || !object)
	{
		return 2;
	}
	return SF_Repair_BSScript__IVirtualMachine_SetPropertyValue(machine, object.get(), propertyName, value,
		callback)
		? 0
		: 3;
}
