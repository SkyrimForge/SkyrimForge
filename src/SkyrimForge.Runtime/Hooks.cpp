#include "Shared.h"
#include "CodeWrites.h"

#include <Windows.h>

#define ZYCORE_STATIC_BUILD
#define ZYDIS_STATIC_BUILD
#include <safetyhook.hpp>

#include <spdlog/spdlog.h>

#include <algorithm>
#include <array>
#include <cstring>
#include <mutex>
#include <optional>
#include <span>
#include <utility>
#include <vector>

namespace
{
	// The reason this thread's last hook was not written. SF_Hook_Fault returns it.
	thread_local PatchFault t_hookFault = PatchFault::None;

	std::uintptr_t Fail(PatchFault fault)
	{
		t_hookFault = fault;
		return 0;
	}

	// An absolute jump stub, as SKSE's trampoline and SF_Code_AllocateJump write one: FF 25 with a zero displacement, then the destination.
	bool IsTrampolineStub(std::uintptr_t address)
	{
		constexpr DWORD readableExecutable = PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY;
		MEMORY_BASIC_INFORMATION information{};
		return VirtualQuery(reinterpret_cast<const void*>(address), &information, sizeof(information)) != 0 && information.State == MEM_COMMIT &&
			(information.Protect & readableExecutable) != 0 && (information.Protect & PAGE_GUARD) == 0 &&
			address + absoluteJumpLength <= reinterpret_cast<std::uintptr_t>(information.BaseAddress) + information.RegionSize &&
			std::memcmp(reinterpret_cast<const void*>(address), absoluteJump, sizeof(absoluteJump)) == 0;
	}

	// Requiring a target in the site's section or an absolute jump stub rejects most data bytes that equal the opcode.
	// A jump into a listed function part, past its first byte, is rejected.
	std::uintptr_t GetBranchTarget(std::uintptr_t site, std::uint8_t opcode, bool recorded)
	{
		std::uintptr_t sectionBegin = 0;
		std::uintptr_t sectionEnd = 0;
		if (!SF_Code_FindCodeSection(site, &sectionBegin, &sectionEnd) || site + branchLength > sectionEnd || *reinterpret_cast<const std::uint8_t*>(site) != opcode)
		{
			return 0;
		}
		const std::uintptr_t target = (site + branchLength) + *reinterpret_cast<const std::int32_t*>(site + 1);
		if (recorded)
		{
			return target;
		}
		if (target >= sectionBegin && target < sectionEnd)
		{
			std::uintptr_t functionBegin = 0;
			std::uintptr_t functionEnd = 0;
			return opcode == jumpOpcode && SF_Code_FunctionBounds(target, &functionBegin, &functionEnd) && functionBegin != target ? 0 : target;
		}
		return IsTrampolineStub(target) ? target : 0;
	}

	// Returns the end of the function at an address, or 0 if no exception directory entry begins there.
	// In the game's executables, a split function's later parts are contiguous and chained, and a function's first entry is not chained.
	std::uintptr_t GetFunctionEnd(std::uintptr_t function)
	{
		constexpr std::uint8_t chainInfo = 0x4;
		DWORD64 imageBase = 0;
		const RUNTIME_FUNCTION* entry = RtlLookupFunctionEntry(function, &imageBase, nullptr);
		if (entry == nullptr || imageBase + entry->BeginAddress != function)
		{
			return 0;
		}
		std::uintptr_t end = imageBase + entry->EndAddress;
		while (const RUNTIME_FUNCTION* part = RtlLookupFunctionEntry(end, &imageBase, nullptr))
		{
			const auto* unwindInfo = reinterpret_cast<const std::uint8_t*>(imageBase + part->UnwindData);
			if (imageBase + part->BeginAddress != end || ((unwindInfo[0] >> 3) & chainInfo) == 0)
			{
				return end;
			}
			end = imageBase + part->EndAddress;
		}
		return end;
	}

	// Returns the displaced target, which for a branch an earlier hook replaced is that hook's. The stub is written whole before the branch changes.
	std::uintptr_t WriteBranch(std::uint8_t opcode, std::uintptr_t site, std::uintptr_t replacement, const char* owner)
	{
		SF_Code_ClearConflictOwner();
		t_hookFault = PatchFault::None;
		std::scoped_lock lock{ g_codeWritesLock };
		if (const PatchFault fault = SF_Code_CheckImage(site, branchLength); fault != PatchFault::None)
		{
			return Fail(fault);
		}
		if (SF_Code_OverlapsWriteNotAt(site, branchLength))
		{
			return Fail(PatchFault::Overlap);
		}
		// HasWriteAt names the recorded write's owner, which the Overlap below reports.
		const bool replaced = SF_Code_HasWriteAt(site);
		const std::uintptr_t displaced = GetBranchTarget(site, opcode, replaced);
		if (displaced == 0)
		{
			return Fail(replaced ? PatchFault::Overlap : PatchFault::NotBranch);
		}
		SF_Code_ClearConflictOwner();
		const std::uintptr_t stub = SF_Code_AllocateJump(site, replacement);
		if (stub == 0)
		{
			return Fail(PatchFault::NoNearMemory);
		}
		const std::vector<std::uint8_t> branch = SF_Code_MakeBranch(opcode, site, stub, branchLength);
		REL::safe_write(site, branch.data(), branch.size());
		FlushInstructionCache(GetCurrentProcess(), reinterpret_cast<void*>(site), branch.size());
		SF_Code_RecordWrite(site, branchLength, owner, opcode == callOpcode ? "replaced the call" : "replaced the jump", CodeWriteKind::Write, 0, {}, std::nullopt, displaced);
		return displaced;
	}

	// An unconditional jump with a 32-bit displacement, or one through an address, which SafetyHook moves whole.
	bool IsJump(std::uintptr_t address)
	{
		const auto* code = reinterpret_cast<const std::uint8_t*>(address);
		return code[0] == jumpOpcode || (code[0] == absoluteJump[0] && code[1] == absoluteJump[1]);
	}

	// CommonLib's id2offset ends the process for an identifier the library does not contain.
	bool IsAddressLibraryIdentifier(std::uint64_t identifier)
	{
		return REL::IDDB::get().names(identifier);
	}

	// Raised by the first table entry a probe's call reads. The fault handler records only fault codes, which this is not.
	constexpr DWORD probeExceptionCode = 0xE0534650;

	// More entries than any table CommonLib declares.
	constexpr std::uint32_t probedEntryCount = 0x400;

	// A probe's result for a call that reads no entry of the object's first table.
	constexpr std::uint32_t noEntry = probedEntryCount;

	template <std::uint32_t Entry>
	void ReportEntry()
	{
		const ULONG_PTR entry = Entry;
		RaiseException(probeExceptionCode, EXCEPTION_NONCONTINUABLE, 1, &entry);
	}

	template <std::uint32_t... Entries>
	constexpr std::array<void (*)(), sizeof...(Entries)> MakeFirstTable(std::integer_sequence<std::uint32_t, Entries...>)
	{
		return { &ReportEntry<Entries>... };
	}

	constexpr std::array<void (*)(), probedEntryCount> g_firstTable = MakeFirstTable(std::make_integer_sequence<std::uint32_t, probedEntryCount>());
	constexpr std::array<void (*)(), probedEntryCount> g_otherTable = [] {
		std::array<void (*)(), probedEntryCount> table{};
		table.fill(&ReportEntry<noEntry>);
		return table;
	}();

	int ReadEntry(const EXCEPTION_POINTERS* exception, std::uint32_t& entry)
	{
		if (exception->ExceptionRecord->ExceptionCode != probeExceptionCode)
		{
			return EXCEPTION_CONTINUE_SEARCH;
		}
		entry = static_cast<std::uint32_t>(exception->ExceptionRecord->ExceptionInformation[0]);
		return EXCEPTION_EXECUTE_HANDLER;
	}

	// Whether the entry and every entry before it address executable memory. A table is followed by data, such as the next table's locator.
	bool ReachesEntry(std::uintptr_t vtable, std::uint32_t index)
	{
		constexpr DWORD executable = PAGE_EXECUTE | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY;
		std::uintptr_t regionBegin = 0;
		std::uintptr_t regionEnd = 0;
		for (std::uint32_t i = 0; i <= index; ++i)
		{
			const std::uintptr_t entry = reinterpret_cast<const std::uintptr_t*>(vtable)[i];
			if (entry >= regionBegin && entry < regionEnd)
			{
				continue;
			}
			MEMORY_BASIC_INFORMATION information{};
			if (VirtualQuery(reinterpret_cast<const void*>(entry), &information, sizeof(information)) == 0 || information.State != MEM_COMMIT
				|| (information.Protect & executable) == 0)
			{
				return false;
			}
			regionBegin = reinterpret_cast<std::uintptr_t>(information.BaseAddress);
			regionEnd = regionBegin + information.RegionSize;
		}
		return true;
	}

	// Returns the entry of the first table the call reads, or noEntry.
	std::uint32_t RunProbe(void (*probe)(void*))
	{
		std::array<const void*, 0x80> object{};
		object.fill(g_otherTable.data());
		object[0] = g_firstTable.data();
		std::uint32_t entry = noEntry;
		__try
		{
			probe(object.data());
		}
		__except (ReadEntry(GetExceptionInformation(), entry))
		{
		}
		return entry;
	}
}

SF_EXPORT std::uintptr_t SF_Hook_FunctionAddress(std::uint64_t se, std::uint64_t ae, std::uint64_t vr, std::uint64_t vrOffset)
{
	if (vrOffset != 0 && REL::Module::IsVR())
	{
		return REL::Offset(vrOffset).address();
	}
	const std::uint64_t identifier = REL::Relocate(se, ae, vr);
	if (!IsAddressLibraryIdentifier(identifier))
	{
		spdlog::error("The address library does not contain identifier {}.", identifier);
		return 0;
	}
	return REL::ID(identifier).address();
}

// CommonLib writes 0 if it states no identifier for this runtime.
SF_EXPORT bool SF_AddressLibrary_Names(std::uint64_t se, std::uint64_t ae, std::uint64_t vr, std::uint64_t vrOffset)
{
	if (vrOffset != 0 && REL::Module::IsVR())
	{
		return true;
	}
	const std::uint64_t identifier = REL::Relocate(se, ae, vr);
	return identifier != 0 && IsAddressLibraryIdentifier(identifier);
}

SF_EXPORT std::uintptr_t SF_Hook_VTable(const char* name, std::uint32_t table)
{
	return SF_VTable_Lookup(name, table);
}

const RE::RTTI::CompleteObjectLocator* SF_RTTI_Locator(std::uintptr_t vtable)
{
	return *reinterpret_cast<const RE::RTTI::CompleteObjectLocator* const*>(vtable - sizeof(void*));
}

std::vector<const RE::RTTI::BaseClassDescriptor*> SF_RTTI_BaseClasses(std::uintptr_t vtable)
{
	const RE::RTTI::ClassHierarchyDescriptor* hierarchy = SF_RTTI_Locator(vtable)->classDescriptor.get();
	// CommonLib declares the base class array as one descriptor. It is an array of offsets from the image base, one for each base.
	const auto* offsets = reinterpret_cast<const std::uint32_t*>(hierarchy->baseClassArray.get());
	const std::uintptr_t imageBase = REL::Module::get().base();
	std::vector<const RE::RTTI::BaseClassDescriptor*> bases;
	for (std::uint32_t i = 0; i < hierarchy->numBaseClasses; ++i)
	{
		bases.push_back(reinterpret_cast<const RE::RTTI::BaseClassDescriptor*>(imageBase + offsets[i]));
	}
	return bases;
}

// Writes the index, in CommonLib's array of the type's tables, of the table at the start of the base class's subobject.
// Returns 0 when the table is found, 1 when no address is known for the type's first table, 2 when none is known for the base class's,
// 3 when the type has no such base class, 4 when the base class occurs more than once among its bases, 5 when it is a virtual base,
// and 6 when no table with a known address begins at its subobject.
SF_EXPORT std::int32_t SF_Hook_FindVTable(const char* typeName, const char* baseTypeName, std::uint32_t* table)
{
	const std::uintptr_t typeTable = SF_VTable_Lookup(typeName, 0);
	if (typeTable == 0)
	{
		return 1;
	}
	const std::uintptr_t baseTable = SF_VTable_Lookup(baseTypeName, 0);
	if (baseTable == 0)
	{
		return 2;
	}
	const RE::RTTI::TypeDescriptor* baseType = SF_RTTI_Locator(baseTable)->typeDescriptor.get();
	const RE::RTTI::BaseClassDescriptor* match = nullptr;
	for (const RE::RTTI::BaseClassDescriptor* base : SF_RTTI_BaseClasses(typeTable))
	{
		if (base->typeDescriptor.get() == baseType)
		{
			if (match != nullptr)
			{
				return 4;
			}
			match = base;
		}
	}
	if (match == nullptr)
	{
		return 3;
	}
	// A virtual base's displacement is an offset within the virtual base table, not within the object.
	const RE::RTTI::PMD& position = match->pmd;
	if (position.pDisp != -1)
	{
		return 5;
	}
	// CommonLib pairs each edition's tables by position, so a table the running edition lacks comes after every table it has.
	for (std::uint32_t i = 0;; ++i)
	{
		const std::uintptr_t candidate = SF_VTable_Lookup(typeName, i);
		if (candidate == 0)
		{
			return 6;
		}
		if (SF_RTTI_Locator(candidate)->offset == static_cast<std::uint32_t>(position.mDisp))
		{
			*table = i;
			return 0;
		}
	}
}

// Writes the index, in CommonLib's array of the type's tables, of the table that CommonLib's own call of a virtual function reads on this runtime, and the entry it reads.
// Each class SF_VirtualFunctions lists for the name that is the type or one of its bases is probed, and every one whose call reads an entry must give the same table and entry.
// Returns 0 when the table and entry are found, 1 when no address is known for the type's first table, 2 when no such class is listed,
// 3 when one declares more than one function of the name, 4 when two give different tables or entries, 5 when one occurs more than once among the type's bases, is a virtual base,
// or begins no table of the type, 6 when no call of the function reads an entry of its class's first table on this runtime,
// and 7 when the type's table on this runtime does not reach the entry.
SF_EXPORT std::int32_t SF_Hook_FindVirtualFunction(const char* typeName, const char* functionName, std::uint32_t* table, std::uint32_t* index)
{
	if (SF_VTable_Lookup(typeName, 0) == 0)
	{
		return 1;
	}
	bool declared = false;
	std::optional<std::pair<std::uint32_t, std::uint32_t>> found;
	for (const SF_VirtualFunction& function : SF_VirtualFunctions())
	{
		if (std::strcmp(function.functionName, functionName) != 0)
		{
			continue;
		}
		std::uint32_t baseTable = 0;
		const std::int32_t status = SF_Hook_FindVTable(typeName, function.typeName, &baseTable);
		// The declaring class has no table on this runtime, or is neither the type nor one of its bases.
		if (status == 2 || status == 3)
		{
			continue;
		}
		declared = true;
		if (status != 0)
		{
			return 5;
		}
		if (function.probe == nullptr)
		{
			return 3;
		}
		const std::uint32_t entry = RunProbe(function.probe);
		if (entry == noEntry)
		{
			continue;
		}
		const std::pair located{ baseTable, entry };
		if (found.has_value() && *found != located)
		{
			return 4;
		}
		found = located;
	}
	if (!declared)
	{
		return 2;
	}
	if (!found.has_value())
	{
		return 6;
	}
	if (!ReachesEntry(SF_VTable_Lookup(typeName, found->first), found->second))
	{
		return 7;
	}
	*table = found->first;
	*index = found->second;
	return 0;
}

// Valid until this thread's next hook.
SF_EXPORT PatchFault SF_Hook_Fault()
{
	return t_hookFault;
}

// An entry an earlier hook replaced is replaced again, and the earlier replacement is returned.
// Otherwise the entry must address code. An index past the table's end can address an entry of the next table, which passes this test.
SF_EXPORT std::uintptr_t SF_Hook_WriteVirtual(std::uintptr_t vtable, std::uint32_t index, std::uintptr_t replacement, const char* owner)
{
	SF_Code_ClearConflictOwner();
	t_hookFault = PatchFault::None;
	const std::uintptr_t slot = vtable + sizeof(void*) * index;
	std::scoped_lock lock{ g_codeWritesLock };
	if (SF_Code_OverlapsWriteNotAt(slot, sizeof(void*)))
	{
		return Fail(PatchFault::Overlap);
	}
	const bool replaced = SF_Code_HasWriteAt(slot);
	SF_Code_ClearConflictOwner();
	const std::uintptr_t existing = *reinterpret_cast<std::uintptr_t*>(slot);
	std::uintptr_t sectionBegin = 0;
	std::uintptr_t sectionEnd = 0;
	if (!replaced && !SF_Code_FindCodeSection(existing, &sectionBegin, &sectionEnd))
	{
		return Fail(PatchFault::NotCode);
	}
	REL::safe_write(slot, replacement);
	SF_Code_RecordWrite(slot, sizeof(void*), owner, "replaced a virtual method table entry");
	return existing;
}

// Returns 0 if no exception directory entry begins at the caller.
// A data byte equal to E8 is decoded as a call too, and is rejected unless its computed target is the callee.
// A call SF_Hook_WriteCall replaced is found if one of its replacements displaced the callee, as the first does unless another patch changed the call before it.
SF_EXPORT std::uintptr_t SF_Hook_FindCall(std::uintptr_t caller, std::uintptr_t callee, std::uint32_t occurrence)
{
	if (caller == 0 || callee == 0)
	{
		return 0;
	}
	const std::uintptr_t end = GetFunctionEnd(caller);
	std::uint32_t matchCount = 0;
	for (std::uintptr_t candidate = caller; candidate + branchLength <= end; ++candidate)
	{
		const std::uintptr_t target = GetBranchTarget(candidate, callOpcode, false);
		if ((target == callee || (target != 0 && SF_Code_HasDisplacedTarget(candidate, callee))) && matchCount++ == occurrence)
		{
			return candidate;
		}
	}
	return 0;
}

// Finds a call another SKSE plugin replaced, which SF_Hook_FindCall does not find.
SF_EXPORT std::uintptr_t SF_Hook_CallAt(std::uintptr_t function, std::uint32_t seOffset, std::uint32_t aeOffset, std::uint32_t vrOffset)
{
	const std::uint32_t offset = REL::Relocate(seOffset, aeOffset, vrOffset);
	const std::uintptr_t site = function + offset;
	return GetBranchTarget(site, callOpcode, false) != 0 ? site : 0;
}

SF_EXPORT std::uintptr_t SF_Hook_WriteCall(std::uintptr_t site, std::uintptr_t replacement, const char* owner)
{
	return WriteBranch(callOpcode, site, replacement, owner);
}

SF_EXPORT std::uintptr_t SF_Hook_WriteJump(std::uintptr_t site, std::uintptr_t replacement, const char* owner)
{
	return WriteBranch(jumpOpcode, site, replacement, owner);
}

// SafetyHook moves the instructions its jump overwrites to the trampoline returned. A jump an earlier hook or another module wrote at the entry is moved the same way,
// so the trampoline jumps to that hook. A recorded write at the entry is accepted only if it begins with such a jump, since SafetyHook then moves the jump alone.
SF_EXPORT std::uintptr_t SF_Hook_WriteEntry(std::uintptr_t target, std::uintptr_t replacement, const char* owner)
{
	SF_Code_ClearConflictOwner();
	t_hookFault = PatchFault::None;
	std::scoped_lock lock{ g_codeWritesLock };
	// Tested over the jump's five bytes before SafetyHook decodes them, so an earlier write's owner is reported rather than a decoding failure.
	if (const PatchFault fault = SF_Code_CheckImage(target, branchLength); fault != PatchFault::None)
	{
		return Fail(fault);
	}
	if (SF_Code_OverlapsWriteNotAt(target, branchLength) || (SF_Code_HasWriteAt(target) && !IsJump(target)))
	{
		return Fail(PatchFault::Overlap);
	}
	SF_Code_ClearConflictOwner();

	auto created = safetyhook::InlineHook::create(reinterpret_cast<void*>(target), reinterpret_cast<void*>(replacement), safetyhook::InlineHook::StartDisabled);
	if (!created)
	{
		// SafetyHook writes a fourteen-byte jump when no trampoline lies within reach, which cannot move an instruction relative to its own address.
		const auto errorType = created.error().type;
		const bool allocationFailed = errorType == safetyhook::InlineHook::Error::BAD_ALLOCATION || errorType == safetyhook::InlineHook::Error::IP_RELATIVE_INSTRUCTION_OUT_OF_RANGE;
		return Fail(allocationFailed ? PatchFault::NoNearMemory : PatchFault::NotRelocatable);
	}
	const std::span<const std::uint8_t> moved = created->original_bytes();
	if (const PatchFault fault = SF_Code_CheckImage(target, moved.size()); fault != PatchFault::None)
	{
		return Fail(fault);
	}
	if (SF_Code_OverlapsWriteNotAt(target, moved.size()))
	{
		return Fail(PatchFault::Overlap);
	}
	if (const PatchFault fault = SF_Code_CheckMoved(target, moved.size()); fault != PatchFault::None)
	{
		return Fail(fault);
	}
	// SafetyHook can report a skipped write as done, so the entry is compared with the moved bytes.
	if (!created->enable() || std::ranges::equal(moved, std::span{ reinterpret_cast<const std::uint8_t*>(target), moved.size() }))
	{
		return Fail(PatchFault::HookNotWritten);
	}
	SF_Code_RecordWrite(target, moved.size(), owner, "detoured the function");
	const std::uintptr_t trampoline = created->trampoline().address();
	// Never destroyed, since destroying it writes the original bytes back while game threads may run them.
	new safetyhook::InlineHook{ std::move(*created) };
	return trampoline;
}
