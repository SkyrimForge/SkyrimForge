// Neither the factory signature IMenu*() nor the call signature void(const FxDelegateArgs&) passes a registration, so a template instantiates one function for each.
#include <RE/Skyrim.h>

#include <array>
#include <cstddef>
#include <cstdint>
#include <mutex>
#include <span>
#include <string>
#include <utility>
#include <vector>

namespace
{
	constexpr std::size_t registrationCount = 32;
	constexpr std::size_t callCapacity = 256;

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
	};

	std::array<MenuRegistration, registrationCount> g_registrations{};
	std::array<CallRegistration, callCapacity> g_calls{};

	// Plugins may register from any thread.
	std::mutex g_registrationMutex;
	std::size_t g_usedRegistrationCount = 0;
	std::size_t g_usedCallCount = 0;

	using MessageHandler = std::int32_t (*)(std::int32_t, std::uint32_t);
	MessageHandler g_messageHandler = nullptr;

	using CallHandler = void (*)(std::int32_t, const RE::FxDelegateArgs*);
	CallHandler g_callHandler = nullptr;

	template <std::size_t Index>
	void CallForRegistration(const RE::FxDelegateArgs& a_args)
	{
		if (g_callHandler != nullptr)
		{
			g_callHandler(g_calls[Index].token, &a_args);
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

// Both handlers run on the game's interface thread with the game stopped, so they may call the game directly.
extern "C" __declspec(dllexport) void SF_ManagedMenu_SetHandlers(std::int32_t (*messageHandler)(std::int32_t, std::uint32_t),
	void (*callHandler)(std::int32_t, const RE::FxDelegateArgs*))
{
	g_messageHandler = messageHandler;
	g_callHandler = callHandler;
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

extern "C" __declspec(dllexport) const RE::GFxValue* SF_FxDelegateArgs_Arg(const RE::FxDelegateArgs* args, std::uint32_t index)
{
	return &(*args)[index];
}

extern "C" __declspec(dllexport) void SF_FxDelegateArgs_RespondWith(const RE::FxDelegateArgs* args, const RE::GFxValue* const* values, std::int32_t count)
{
	ResponseValues response{ { values, static_cast<std::size_t>(count) } };
	args->Respond(response);
}
