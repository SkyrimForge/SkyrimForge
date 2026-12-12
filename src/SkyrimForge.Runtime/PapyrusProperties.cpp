#include "Shared.h"
#include <cstdint>
// receiverTypeId identifies the receiver's own class. For a form it is the runtime form type.
bool SF_Papyrus_FindBoundObject(RE::BSScript::Internal::VirtualMachine* machine, const void* receiver, std::int32_t receiverTypeId,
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
// Whether the object's class is className or extends it. Papyrus compares class names without case.
SF_EXPORT bool SF_Papyrus_IsInstance(const RE::BSScript::Object* object, const char* className)
{
	for (const RE::BSScript::ObjectTypeInfo* type = object->GetTypeInfo(); type != nullptr; type = type->GetParent())
	{
		if (_stricmp(type->GetName(), className) == 0)
		{
			return true;
		}
	}
	return false;
}
namespace
{
	// Finds the instance of className, or of a class that extends it: scriptObject if it is one, or the instance bound to the receiver if scriptObject is null.
	bool FindInstance(RE::BSScript::Internal::VirtualMachine* machine, const void* receiver, std::int32_t receiverTypeId, RE::BSScript::Object* scriptObject,
		const char* className, RE::BSTSmartPointer<RE::BSScript::Object>& out)
	{
		if (scriptObject == nullptr)
		{
			return SF_Papyrus_FindBoundObject(machine, receiver, receiverTypeId, className, out) && out;
		}
		if (!SF_Papyrus_IsInstance(scriptObject, className))
		{
			return false;
		}
		out.reset(scriptObject);
		return true;
	}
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
	// Returns 0 for an auto property of the instance, 1 for a null name or no VM, 2 for no instance, 3 for no such property, and 4 for a property that is not auto.
	std::int32_t FindAutoProperty(const void* receiver, std::int32_t receiverTypeId, RE::BSScript::Object* scriptObject, const char* className, const char* propertyName,
		RE::BSTSmartPointer<RE::BSScript::Object>& object, const RE::BSScript::PropertyTypeInfo*& property)
	{
		RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
		if (machine == nullptr || className == nullptr || propertyName == nullptr)
		{
			return 1;
		}
		if (!FindInstance(machine, receiver, receiverTypeId, scriptObject, className, object))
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
	return SF_Papyrus_FindBoundObject(machine, receiver, receiverTypeId, className, object) && object ? 0 : 2;
}
// Returns the statuses of SF_Papyrus_HasBoundObject. On 0, retained receives the bound object with a reference taken for the caller, who releases it.
SF_EXPORT std::int32_t SF_Papyrus_RetainBoundObject(const void* receiver, std::int32_t receiverTypeId, const char* className,
	RE::BSScript::Object** retained)
{
	*retained = nullptr;
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	if (!SF_Papyrus_FindBoundObject(machine, receiver, receiverTypeId, className, object) || !object)
	{
		return 2;
	}
	// Taken before the smart pointer releases its reference, so an unbind on another thread cannot delete the object first.
	object->IncRef();
	*retained = object.get();
	return 0;
}
// The returned pointer is valid while the script object is bound or retained.
// rawType receives the declared type unmangled, so any object class is kObject and any object array kObjectArray.
SF_EXPORT std::int32_t SF_Papyrus_PropertySlot(const void* receiver, std::int32_t receiverTypeId, RE::BSScript::Object* scriptObject,
	const char* className, const char* propertyName, RE::BSScript::Variable** variable, RE::BSScript::TypeInfo::RawType* rawType)
{
	*variable = nullptr;
	*rawType = RE::BSScript::TypeInfo::RawType::kNone;
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	if (const std::int32_t error = FindAutoProperty(receiver, receiverTypeId, scriptObject, className, propertyName, object, property); error != 0)
	{
		return error;
	}
	*rawType = property->type.GetUnmangledRawType();
	// autoVarIndex is read from a .pex that can be older than the code reading it.
	if (property->autoVarIndex >= object->GetTypeInfo()->GetTotalNumVariables())
	{
		return 5;
	}
	*variable = &object->variables[property->autoVarIndex];
	return 0;
}
// Writes a None array of the declared type, as the VM does for an assignment of None. SetNone would write the plain None type.
SF_EXPORT std::int32_t SF_Papyrus_ClearPropertyArray(const void* receiver, std::int32_t receiverTypeId, RE::BSScript::Object* scriptObject,
	const char* className, const char* propertyName)
{
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	if (const std::int32_t error = FindAutoProperty(receiver, receiverTypeId, scriptObject, className, propertyName, object, property); error != 0)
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
// Writes one object, or an array when array is true, to a property declaring an object or an array of objects. An object of a game class is written bound to that class,
// an object of a script's class as that script's instance bound to the object, and a null object as a None of the class.
// Every object is checked before anything is written, so a failure writes nothing.
// Returns 0, the statuses of FindDeclaredProperty but 5, 4 for a property declaring another type, or the statuses of SF_Papyrus_WriteObjects.
SF_EXPORT std::int32_t SF_Papyrus_SetVariableObjects(RE::BSScript::Variable* variable, const char* className, const char* propertyName, bool array,
	const void* const* objects, const std::int32_t* typeIds, std::uint32_t count, std::uint32_t* failedIndex)
{
	*failedIndex = 0;
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	std::int32_t declaredClass = 0;
	const std::int32_t status = FindDeclaredProperty(className, propertyName, type, property, declaredClass);
	if (property != nullptr && property->type.GetUnmangledRawType() != (array ? RE::BSScript::TypeInfo::RawType::kObjectArray : RE::BSScript::TypeInfo::RawType::kObject))
	{
		return 4;
	}
	if (status != 0 && status != 5)
	{
		return status;
	}
	return SF_Papyrus_WriteObjects(*variable, property->type, declaredClass, status == 0, objects, typeIds, count, failedIndex);
}
// Allocates an array of the declared type and writes it to variable. Returns 4, allocating nothing, when the property declares another type than arrayType.
SF_EXPORT std::int32_t SF_Papyrus_PropertyArray(const char* className,
	const char* propertyName, RE::BSScript::Variable* variable, RE::BSScript::TypeInfo::RawType arrayType, std::uint32_t size,
	RE::BSScript::Array** array)
{
	*array = nullptr;
	RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo> type;
	const RE::BSScript::PropertyTypeInfo* property = nullptr;
	std::int32_t elementType = 0;
	const std::int32_t status = FindDeclaredProperty(className, propertyName, type, property, elementType);
	if (property != nullptr && property->type.GetUnmangledRawType() != arrayType)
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
		return 10;
	}
	// SetArray gives the Variable its own reference, so the returned array outlives this call.
	variable->SetArray(allocatedArray);
	*array = allocatedArray.get();
	return 0;
}
SF_EXPORT std::int32_t SF_Papyrus_GetPropertyIntoCallback(const void* receiver, std::int32_t receiverTypeId, RE::BSScript::Object* scriptObject,
	const char* className, const char* propertyName, RE::BSScript::IStackCallbackFunctor* callback)
{
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr || propertyName == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	if (!FindInstance(machine, receiver, receiverTypeId, scriptObject, className, object))
	{
		return 2;
	}
	RE::BSTSmartPointer<RE::BSScript::IStackCallbackFunctor> callbackReference(callback);
	return machine->GetPropertyValue(object, propertyName, callbackReference) ? 0 : 3;
}
// The VM copies the value during this call and releases the callback as it returns, before the setter runs.
SF_EXPORT std::int32_t SF_Papyrus_SetPropertyIntoCallback(const void* receiver, std::int32_t receiverTypeId, RE::BSScript::Object* scriptObject,
	const char* className, const char* propertyName, RE::BSScript::Variable* value,
	RE::BSScript::IStackCallbackFunctor* callback)
{
	RE::BSScript::Internal::VirtualMachine* machine = RE::BSScript::Internal::VirtualMachine::GetSingleton();
	if (machine == nullptr || className == nullptr || propertyName == nullptr)
	{
		return 1;
	}
	RE::BSTSmartPointer<RE::BSScript::Object> object;
	if (!FindInstance(machine, receiver, receiverTypeId, scriptObject, className, object))
	{
		return 2;
	}
	// The VM writes nothing for a None of no type, which C# passes for a null array, so it is given the declared type, as the VM does for an assignment of None.
	if (const RE::BSScript::PropertyTypeInfo* property = FindProperty(object->GetTypeInfo(), propertyName);
		property != nullptr && value->GetType().GetRawType() == RE::BSScript::TypeInfo::RawType::kNone)
	{
		*value = RE::BSScript::Variable(property->type);
	}
	RE::BSTSmartPointer<RE::BSScript::IStackCallbackFunctor> callbackReference(callback);
	return machine->SetPropertyValue(object, propertyName, *value, callbackReference) ? 0 : 3;
}
