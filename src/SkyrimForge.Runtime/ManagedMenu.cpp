// Neither the factory signature IMenu*() nor the call signature void(const FxDelegateArgs&) passes a registration, so a template instantiates one function for each.
#include "Shared.h"

#include <algorithm>
#include <array>
#include <bitset>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <mutex>
#include <span>
#include <string>
#include <utility>
#include <vector>

namespace
{
	constexpr std::size_t registrationCount = 32;
	constexpr std::size_t callCapacity = 256;
	constexpr std::uint32_t acceptIndex = 1;

	struct MenuRegistration
	{
		std::int32_t token = 0;
		std::string movieFile;
		std::uint32_t flags = 0;
		std::int8_t depth = 3;
		std::uint32_t context = 0;
		std::size_t firstCall = 0;
		std::size_t callCount = 0;
	};

	struct CallRegistration
	{
		std::int32_t token = 0;
		std::string name;
		// The primary virtual table of the game's FxDelegateHandler type the call is registered with, or 0 for a call of a custom menu.
		std::uintptr_t handlerTable = 0;
		// The handler this one displaced when an object of that type last registered its calls, or null.
		RE::FxDelegateHandler::CallbackFn* displaced = nullptr;
	};

	using AcceptFunction = void(RE::FxDelegateHandler*, RE::FxDelegateHandler::CallbackProcessor*);

	struct HookedHandler
	{
		std::uintptr_t handlerTable = 0;
		AcceptFunction* displaced = nullptr;
	};

	std::array<MenuRegistration, registrationCount> g_registrations{};
	std::array<CallRegistration, callCapacity> g_calls{};
	std::vector<HookedHandler> g_hookedHandlers;

	// Plugins may register from any thread.
	std::mutex g_registrationMutex;
	std::size_t g_usedRegistrationCount = 0;
	std::size_t g_usedCallCount = 0;

	using MessageHandler = std::int32_t (*)(std::int32_t, std::uint32_t);
	MessageHandler g_messageHandler = nullptr;

	using CallHandler = void (*)(std::int32_t, const RE::FxDelegateArgs*, RE::FxDelegateHandler::CallbackFn*);
	CallHandler g_callHandler = nullptr;

	template <std::size_t Index>
	void CallForRegistration(const RE::FxDelegateArgs& a_args)
	{
		if (g_callHandler != nullptr)
		{
			g_callHandler(g_calls[Index].token, &a_args, g_calls[Index].displaced);
		}
	}

	template <std::size_t... Index>
	constexpr std::array<RE::FxDelegateHandler::CallbackFn*, sizeof...(Index)> MakeCallFunctions(std::index_sequence<Index...>)
	{
		return { &CallForRegistration<Index>... };
	}

	const std::array<RE::FxDelegateHandler::CallbackFn*, callCapacity> g_callFunctions = MakeCallFunctions(std::make_index_sequence<callCapacity>{});

	class ManagedMenu : public RE::IMenu
	{
	public:
		explicit ManagedMenu(const MenuRegistration& a_registration) :
			registration(a_registration)
		{
			depthPriority = a_registration.depth;
			menuFlags = static_cast<RE::UI_MENU_FLAGS>(a_registration.flags);
			inputContext = static_cast<RE::UserEvents::INPUT_CONTEXT_ID>(a_registration.context);
			if (!a_registration.movieFile.empty())
			{
				RE::BSScaleformManager* manager = RE::BSScaleformManager::GetSingleton();
				if (manager != nullptr)
				{
					manager->LoadMovie(this, uiMovie, a_registration.movieFile.c_str());
				}
			}
		}

		// Called by the FxDelegate that LoadMovie creates, before the movie's first frame.
		void Accept(CallbackProcessor* a_processor) override
		{
			for (std::size_t i = registration.firstCall; i < registration.firstCall + registration.callCount; ++i)
			{
				a_processor->Process(RE::GString(g_calls[i].name.c_str()), g_callFunctions[i]);
			}
		}

		RE::UI_MESSAGE_RESULTS ProcessMessage(RE::UIMessage& a_message) override
		{
			if (g_messageHandler == nullptr)
			{
				return RE::UI_MESSAGE_RESULTS::kPassOn;
			}
			return static_cast<RE::UI_MESSAGE_RESULTS>(g_messageHandler(registration.token, static_cast<std::uint32_t>(a_message.type.get())));
		}

		// CommonLib's AdvanceMovie and PostDisplay dereference uiMovie, which is null if the movie did not load.
		void AdvanceMovie(float a_interval, std::uint32_t a_currentTime) override
		{
			if (uiMovie != nullptr)
			{
				RE::IMenu::AdvanceMovie(a_interval, a_currentTime);
			}
		}

		void PostDisplay() override
		{
			if (uiMovie != nullptr)
			{
				RE::IMenu::PostDisplay();
			}
		}

	private:
		// RE::IMenu ends at 0x30 on SE and AE and at 0x40 on VR, where the game writes a menuName at 0x38. This unit is built for all three runtimes, so the base ends at 0x30.
		// Reserving the range confines the game's VR writes to the object, and zero is an empty BSFixedString. Declared first, so that registration lies past the range.
		std::byte vrRuntimeData[0x10]{};

		const MenuRegistration& registration;
	};

	// IMenu inherits GFC_MEMORY_REDEFINE_NEW_IMPL, so new allocates on Scaleform's heap, where the game frees it.
	template <std::size_t Index>
	RE::IMenu* CreateForRegistration()
	{
		return new ManagedMenu(g_registrations[Index]);
	}

	template <std::size_t... Index>
	constexpr std::array<RE::UI::Create_t*, sizeof...(Index)> MakeFactories(std::index_sequence<Index...>)
	{
		return { &CreateForRegistration<Index>... };
	}

	const std::array<RE::UI::Create_t*, registrationCount> g_factories = MakeFactories(std::make_index_sequence<registrationCount>{});

	// Puts the calls registered for a hooked type and a name in front of the handler an object of the type registers for the name.
	class MenuCallProxy : public RE::FxDelegateHandler::CallbackProcessor
	{
	public:
		MenuCallProxy(CallbackProcessor* a_inner, std::uintptr_t a_handlerTable, std::size_t a_callCount) :
			inner(a_inner),
			handlerTable(a_handlerTable),
			callCount(a_callCount)
		{}

		// Each call displaces the handler before it, so the call registered last runs first.
		void Process(const RE::GString& a_name, RE::FxDelegateHandler::CallbackFn* a_method) override
		{
			RE::FxDelegateHandler::CallbackFn* method = a_method;
			for (std::size_t i = 0; i < callCount; ++i)
			{
				CallRegistration& call = g_calls[i];
				if (call.handlerTable == handlerTable && call.name == a_name.c_str())
				{
					call.displaced = method;
					method = g_callFunctions[i];
					processed.set(i);
				}
			}
			inner->Process(a_name, method);
		}

		void ProcessRemaining()
		{
			for (std::size_t i = 0; i < callCount; ++i)
			{
				if (g_calls[i].handlerTable == handlerTable && !processed.test(i))
				{
					Process(RE::GString(g_calls[i].name.c_str()), nullptr);
				}
			}
		}

	private:
		CallbackProcessor* inner;
		std::uintptr_t handlerTable;
		std::size_t callCount;
		std::bitset<callCapacity> processed;
	};

	// Lies only in hooked types' tables, so g_hookedHandlers always has the handler's table.
	void AcceptMenuCalls(RE::FxDelegateHandler* a_handler, RE::FxDelegateHandler::CallbackProcessor* a_processor)
	{
		const std::uintptr_t handlerTable = *reinterpret_cast<const std::uintptr_t*>(a_handler);
		AcceptFunction* displaced = nullptr;
		std::size_t callCount = 0;
		{
			std::scoped_lock lock(g_registrationMutex);
			displaced = std::ranges::find(g_hookedHandlers, handlerTable, &HookedHandler::handlerTable)->displaced;
			callCount = g_usedCallCount;
		}
		MenuCallProxy proxy{ a_processor, handlerTable, callCount };
		displaced(a_handler, &proxy);
		proxy.ProcessRemaining();
	}

	// Whether FxDelegateHandler begins the type's objects at this table, so its second entry is Accept. The mangled name is the same on every runtime.
	bool BeginsWithDelegateHandler(std::uintptr_t handlerTable)
	{
		const auto* locator = *reinterpret_cast<const RE::RTTI::CompleteObjectLocator* const*>(handlerTable - sizeof(void*));
		const RE::RTTI::ClassHierarchyDescriptor* hierarchy = locator->classDescriptor.get();
		// CommonLib declares the base class array as one descriptor. It is an array of offsets from the image base, one for each base.
		const auto* bases = reinterpret_cast<const std::uint32_t*>(hierarchy->baseClassArray.get());
		const std::uintptr_t imageBase = REL::Module::get().base();
		return locator->offset == 0 && std::any_of(bases, bases + hierarchy->numBaseClasses, [imageBase](std::uint32_t base) {
			const auto* descriptor = reinterpret_cast<const RE::RTTI::BaseClassDescriptor*>(imageBase + base);
			return descriptor->pmd.mDisp == 0 && std::strcmp(descriptor->typeDescriptor->mangled_name(), ".?AVFxDelegateHandler@@") == 0;
		});
	}

	// The first value is the response ID, which FxDelegateArgs::Respond writes.
	class ResponseValues : public RE::FxResponseArgsBase
	{
	public:
		explicit ResponseValues(std::span<const RE::GFxValue* const> a_values)
		{
			values.reserve(a_values.size() + 1);
			values.emplace_back();
			for (const RE::GFxValue* value : a_values)
			{
				values.push_back(*value);
			}
		}

		std::uint32_t GetValues(RE::GFxValue** a_params) override
		{
			*a_params = values.data();
			return static_cast<std::uint32_t>(values.size());
		}

	private:
		std::vector<RE::GFxValue> values;
	};
}

// The handler runs on the game's interface thread with the game stopped, so it may call the game directly.
extern "C" __declspec(dllexport) void SF_ManagedMenu_SetHandler(std::int32_t (*handler)(std::int32_t, std::uint32_t))
{
	g_messageHandler = handler;
}

// The handler runs on the game's interface thread with the game stopped, so it may call the game directly.
extern "C" __declspec(dllexport) void SF_MenuCall_SetHandler(void (*handler)(std::int32_t, const RE::FxDelegateArgs*, RE::FxDelegateHandler::CallbackFn*))
{
	g_callHandler = handler;
}

extern "C" __declspec(dllexport) std::int32_t SF_UI_RegisterManagedMenu(const char* name, std::int32_t token, const char* movieFile, std::uint32_t flags, std::int8_t depth,
	std::uint32_t context, const char* const* callNames, const std::int32_t* callTokens, std::uint32_t callCount)
{
	RE::UI* ui = RE::UI::GetSingleton();
	if (ui == nullptr)
	{
		return 1;
	}

	// UI::Register silently leaves an existing entry in place. Checked before a registration is claimed, since a registration is never released.
	if (ui->menuMap.find(RE::BSFixedString(name)) != ui->menuMap.end())
	{
		return 2;
	}

	std::scoped_lock lock(g_registrationMutex);
	if (g_usedRegistrationCount == registrationCount)
	{
		return 3;
	}
	if (callCount > callCapacity - g_usedCallCount)
	{
		return 4;
	}
	const std::size_t firstCall = g_usedCallCount;
	g_usedCallCount += callCount;
	for (std::size_t i = 0; i < callCount; ++i)
	{
		g_calls[firstCall + i] = CallRegistration{ .token = callTokens[i], .name = callNames[i] };
	}
	const std::size_t i = g_usedRegistrationCount++;
	// Filled before the factory is registered, since the game may construct the menu immediately.
	g_registrations[i] = MenuRegistration{
		.token = token,
		.movieFile = movieFile == nullptr ? std::string() : std::string(movieFile),
		.flags = flags,
		.depth = depth,
		.context = context,
		.firstCall = firstCall,
		.callCount = callCount
	};
	ui->Register(name, g_factories[i]);
	return 0;
}

// The replacement of a type's Accept entry remains until the process exits.
extern "C" __declspec(dllexport) std::int32_t SF_UI_RegisterMenuCall(const char* handlerType, const char* name, std::int32_t token)
{
	const std::uintptr_t handlerTable = SF_VTable_Lookup(handlerType, 0);
	if (handlerTable == 0)
	{
		return 1;
	}
	if (!BeginsWithDelegateHandler(handlerTable))
	{
		return 2;
	}

	std::scoped_lock lock(g_registrationMutex);
	if (g_usedCallCount == callCapacity)
	{
		return 3;
	}
	if (std::ranges::find(g_hookedHandlers, handlerTable, &HookedHandler::handlerTable) == g_hookedHandlers.end())
	{
		const std::uintptr_t displaced = SF_Hook_WriteVirtual(handlerTable, acceptIndex, reinterpret_cast<std::uintptr_t>(&AcceptMenuCalls), "SkyrimForge");
		if (displaced == 0)
		{
			return 4;
		}
		g_hookedHandlers.push_back(HookedHandler{ .handlerTable = handlerTable, .displaced = reinterpret_cast<AcceptFunction*>(displaced) });
	}
	g_calls[g_usedCallCount++] = CallRegistration{ .token = token, .name = name, .handlerTable = handlerTable };
	return 0;
}

extern "C" __declspec(dllexport) const RE::GFxValue* SF_FxDelegateArgs_Arg(const RE::FxDelegateArgs* args, std::uint32_t index)
{
	return &(*args)[index];
}

extern "C" __declspec(dllexport) void SF_FxDelegateArgs_RespondWith(const RE::FxDelegateArgs* args, const RE::GFxValue* const* values, std::int32_t count)
{
	ResponseValues response{ { values, static_cast<std::size_t>(count) } };
	args->Respond(response);
}
