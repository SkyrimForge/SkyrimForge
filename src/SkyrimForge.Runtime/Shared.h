#pragma once

// CommonLib first. SKSE.h includes Windows headers through spdlog, whose MAX_PATH, INVALID_HANDLE_VALUE, and REFIID macros break CommonLib's constants of the same names.
#include <RE/Skyrim.h>
#include <SKSE/SKSE.h>

#define SF_EXPORT extern "C" __declspec(dllexport)

inline std::int32_t SF_CopyString(std::string_view text, char* buffer, std::int32_t capacity)
{
	const auto total = static_cast<std::int32_t>(text.size());
	if (total > 0 && total <= capacity)
	{
		std::memcpy(buffer, text.data(), static_cast<std::size_t>(total));
	}
	return total;
}

// Returns null on success and a message otherwise. report must not be null.
extern "C" const char* StartClr(void (*report)(const char*), const char* logDirectory);

// Creates a window, so never call it with the loader lock acquired.
extern "C" void ShowStartFailure(const char* error, bool logged);

extern "C" void SF_Events_Install();

extern "C" bool SF_StartFramework();

// The version of the VR Address Library the bindings are generated against, which Bindings.Generated.cpp defines.
extern const char* const g_vrAddressLibraryVersion;

extern "C" bool SF_FrameworkRunning();

extern "C" void SF_Faults_Install();

std::string SF_Faults_DescribeAddress(const void* address);

// Returns the base address of the loaded module containing the address, or 0 if none does.
std::uintptr_t SF_Code_ModuleBase(std::uintptr_t address);

SF_EXPORT std::uintptr_t SF_Hook_FindCall(std::uintptr_t callerAddress, std::uintptr_t calleeAddress, std::uint32_t occurrence);

SF_EXPORT std::uintptr_t SF_Hook_CallAt(std::uintptr_t function, std::uint32_t seOffset, std::uint32_t aeOffset, std::uint32_t vrOffset);

SF_EXPORT std::uintptr_t SF_Hook_WriteCall(std::uintptr_t site, std::uintptr_t replacement, const char* owner);

SF_EXPORT std::uintptr_t SF_Hook_WriteEntry(std::uintptr_t target, std::uintptr_t replacement, const char* owner);

SF_EXPORT std::uintptr_t SF_Hook_WriteVirtual(std::uintptr_t vtable, std::uint32_t index, std::uintptr_t replacement, const char* owner);

SF_EXPORT std::uint32_t SF_Code_VerifyWrites();

SF_EXPORT bool SF_Code_FunctionBounds(std::uintptr_t address, std::uintptr_t* begin, std::uintptr_t* end);

SF_EXPORT bool SF_Code_IsInstructionStart(std::uintptr_t begin, std::uintptr_t address);

extern "C" bool SF_Code_BranchesInto(std::uintptr_t begin, std::uintptr_t end);

extern "C" bool SF_Code_HasRelativeOperand(std::uintptr_t begin, std::uintptr_t end);

extern "C" bool SF_Code_CallBeforeEnd(std::uintptr_t begin, std::uintptr_t end);

extern "C" bool SF_Code_BranchesWithin(std::uintptr_t begin, std::uintptr_t end);

extern "C" void SF_Saving_Install();

bool SF_PapyrusEvents_SaveRecord(SKSE::SerializationInterface* serialization);

bool SF_PapyrusEvents_LoadRecord(SKSE::SerializationInterface* serialization, std::uint32_t type);

// The game requires this before a load and on a new game.
void SF_PapyrusEvents_RevertAll();

// Searches a linked type's global and then member functions, ignoring case.
RE::BSScript::IFunction* SF_Papyrus_FindFunction(RE::BSScript::ObjectTypeInfo& type, const char* name);

bool SF_Papyrus_DeclaredClassSafely(RE::BSScript::Internal::VirtualMachine* machine, const RE::BSScript::TypeInfo& declaredType, std::int32_t* classId, bool* resolved);

bool SF_Papyrus_FindScriptType(RE::BSScript::Internal::VirtualMachine* machine, const char* className, RE::BSTSmartPointer<RE::BSScript::ObjectTypeInfo>& type);

bool SF_Papyrus_FindBoundObject(RE::BSScript::Internal::VirtualMachine* machine, const void* receiver, std::int32_t receiverTypeId,
	const char* className, RE::BSTSmartPointer<RE::BSScript::Object>& out);
// Writes the single object, for which count is 1, or an array of the objects when declaredType is an array. For a game class, gameClass is true and classId names it,
// and each object is written bound to that class. Otherwise each object's instance of the script class declaredType names is written.
// A null object is written as a None of the class. Every object is checked first, so a failure writes nothing.
// Returns 0, 5 for a declared object type with no class, 11 for an object that does not fit the game class, 12 for an object with no instance of the script class bound to it,
// whose index is written to failedIndex for 11 and 12, and 10 for an array the VM did not allocate.
std::int32_t SF_Papyrus_WriteObjects(RE::BSScript::Variable& variable, const RE::BSScript::TypeInfo& declaredType, std::int32_t classId, bool gameClass,
	const void* const* objects, const std::int32_t* typeIds, std::uint32_t count, std::uint32_t* failedIndex);

void SF_AttachGeneratedEventSinks(bool dataLoaded);

std::uintptr_t SF_VTable_Lookup(const char* name, std::uint32_t table);

// A virtual function a class declares, by the class's VTABLE_ name. The probe calls it as CommonLib's code does, and is null if the class declares more than one of the name.
struct SF_VirtualFunction
{
	const char* typeName;
	const char* functionName;
	void (*probe)(void* object);
};

std::span<const SF_VirtualFunction> SF_VirtualFunctions();

// Shared by every copy of a std::function parameter and the managed side's reference. Destroying the last releases the registration, possibly after the call returns.
struct SF_ManagedCallback
{
	explicit SF_ManagedCallback(std::int32_t a_token) : token(a_token) {}
	SF_ManagedCallback(const SF_ManagedCallback&) = delete;
	SF_ManagedCallback& operator=(const SF_ManagedCallback&) = delete;
	~SF_ManagedCallback();

	std::int32_t token;
};

const RE::RTTI::CompleteObjectLocator* SF_RTTI_Locator(std::uintptr_t vtable);

// The first descriptor is the type's own.
std::vector<const RE::RTTI::BaseClassDescriptor*> SF_RTTI_BaseClasses(std::uintptr_t vtable);

void SF_Lifecycle_Forward(SKSE::MessagingInterface::Message* message);

extern "C" bool SF_Repair_BSScript__IVirtualMachine_GetPropertyValue(
	RE::BSScript::Internal::VirtualMachine* machine, RE::BSScript::Object* object,
	const char* propertyName, RE::BSScript::IStackCallbackFunctor* callback);

extern "C" bool SF_Repair_BSScript__IVirtualMachine_SetPropertyValue(
	RE::BSScript::Internal::VirtualMachine* machine, RE::BSScript::Object* object,
	const char* propertyName, RE::BSScript::Variable* value,
	RE::BSScript::IStackCallbackFunctor* callback);

extern "C" bool SF_Repair_IPackageData_GetDataAsString(const RE::IPackageData* data, RE::BSString* text, const RE::TESPackage* package);

// Returns 0 if the address library lacks the ID. CommonLib would end the process.
SF_EXPORT std::uintptr_t SF_Hook_FunctionAddress(std::uint64_t se, std::uint64_t ae, std::uint64_t vr, std::uint64_t vrOffset = 0);
