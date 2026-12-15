#include "Shared.h"

#include <cstdint>

SF_EXPORT void SF_Player_SetQuestTargets(RE::TESQuest* quest, RE::TESQuestTarget** targets, std::int32_t count)
{
	RE::PlayerCharacter* player = RE::PlayerCharacter::GetSingleton();
	if (player == nullptr || quest == nullptr || count < 0 || (count > 0 && targets == nullptr))
	{
		return;
	}
	{
		RE::BSSpinLockGuard lock{ player->GetQuestTargetsLock() };
		RE::PlayerCharacter::QuestTargetsMap& table = player->GetQuestTargets();
		RE::BSTArray<RE::TESQuestTarget*>* cachedTargets = nullptr;
		if (const auto entry = table.find(quest); entry != table.end())
		{
			cachedTargets = entry->second;
		}
		else if (count > 0)
		{
			cachedTargets = new RE::BSTArray<RE::TESQuestTarget*>();
			table.emplace(quest, cachedTargets);
		}
		if (cachedTargets != nullptr)
		{
			cachedTargets->clear();
			for (std::int32_t i = 0; i < count; ++i)
			{
				cachedTargets->push_back(targets[i]);
			}
		}
	}
	auto& flags = REL::Module::IsVR() ? player->GetVRPlayerRuntimeData()->playerFlags : player->GetPlayerRuntimeData().playerFlags;
	flags.forceQuestTargetRepath = true;
}

SF_EXPORT void SF_Quest_WriteJournalText(RE::BSString* text, const char* description)
{
	if (text != nullptr && description != nullptr)
	{
		*text = description;
	}
}

namespace
{
	void SetInstancePackages(RE::BGSRefAliasInstanceData& instance, RE::TESPackage* const* packages, std::int32_t count)
	{
		auto* list = const_cast<RE::BSTArray<RE::TESPackage*>*>(instance.instancedPackages);
		if (list == nullptr)
		{
			if (count == 0)
			{
				return;
			}
			list = new RE::BSTArray<RE::TESPackage*>();
			instance.instancedPackages = list;
		}
		list->clear();
		for (std::int32_t i = 0; i < count; ++i)
		{
			list->push_back(packages[i]);
		}
	}

	RE::ExtraAliasInstanceArray* GetOrAddInstances(RE::TESObjectREFR& reference)
	{
		auto* instances = reference.extraList.GetByType<RE::ExtraAliasInstanceArray>();
		if (instances == nullptr)
		{
			instances = new RE::ExtraAliasInstanceArray();
			reference.extraList.Add(instances);
		}
		return instances;
	}

	RE::BGSRefAliasInstanceData* AddInstance(RE::ExtraAliasInstanceArray& instances, RE::TESQuest* quest, const RE::BGSBaseAlias* alias)
	{
		auto* instance = RE::malloc<RE::BGSRefAliasInstanceData>();
		if (instance == nullptr)
		{
			SKSE::stl::report_and_fail("out of memory");
		}
		instance->quest = quest;
		instance->alias = alias;
		instance->instancedPackages = nullptr;
		instances.aliases.push_back(instance);
		return instance;
	}
}

// A reference has a second instance of the alias once the alias's quest has started, so the packages are set on the first only.
// A load of a save written before the alias was forced leaves the alias filled and the reference without an instance, so one is created.
SF_EXPORT void SF_AliasInstance_SetPackages(RE::TESObjectREFR* reference, RE::TESQuest* quest, const RE::BGSBaseAlias* alias, RE::TESPackage* const* packages,
	std::int32_t count)
{
	if (reference == nullptr || count < 0 || (count > 0 && packages == nullptr))
	{
		return;
	}
	if (count == 0 && reference->extraList.GetByType<RE::ExtraAliasInstanceArray>() == nullptr)
	{
		return;
	}
	RE::ExtraAliasInstanceArray* instances = GetOrAddInstances(*reference);
	RE::BSWriteLockGuard locker{ instances->lock };
	bool                 found = false;
	for (RE::BGSRefAliasInstanceData* instance : instances->aliases)
	{
		if (instance != nullptr && instance->quest == quest && instance->alias == alias)
		{
			SetInstancePackages(*instance, packages, found ? 0 : count);
			found = true;
		}
	}
	if (!found && count > 0)
	{
		SetInstancePackages(*AddInstance(*instances, quest, alias), packages, count);
	}
}

// ForceRefTo adds no instance to the reference the alias object is already forced to.
SF_EXPORT void SF_AliasInstance_Add(RE::TESObjectREFR* reference, RE::TESQuest* quest, const RE::BGSBaseAlias* alias)
{
	if (reference == nullptr)
	{
		return;
	}
	RE::ExtraAliasInstanceArray* instances = GetOrAddInstances(*reference);
	RE::BSWriteLockGuard locker{ instances->lock };
	for (RE::BGSRefAliasInstanceData* instance : instances->aliases)
	{
		if (instance != nullptr && instance->quest == quest && instance->alias == alias)
		{
			return;
		}
	}
	AddInstance(*instances, quest, alias);
}

SF_EXPORT void SF_AliasInstance_Remove(RE::TESObjectREFR* reference, const RE::TESQuest* quest, const RE::BGSBaseAlias* alias)
{
	if (reference == nullptr)
	{
		return;
	}
	auto* instances = reference->extraList.GetByType<RE::ExtraAliasInstanceArray>();
	if (instances == nullptr)
	{
		return;
	}
	RE::BSWriteLockGuard locker{ instances->lock };
	for (std::uint32_t i = instances->aliases.size(); i-- > 0;)
	{
		RE::BGSRefAliasInstanceData* instance = instances->aliases[i];
		if (instance == nullptr || instance->quest != quest || instance->alias != alias)
		{
			continue;
		}
		instances->aliases.erase(instances->aliases.begin() + i);
		delete instance->instancedPackages;
		RE::free(instance);
	}
}

SF_EXPORT void SF_AliasKeywordForms_Add(RE::BSTHashMap<const RE::BGSRefAlias*, RE::BGSKeywordForm*>* keywordForms, const RE::BGSRefAlias* alias, RE::BGSKeywordForm* keywordForm)
{
	keywordForms->emplace(alias, keywordForm);
}
