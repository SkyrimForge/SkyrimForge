#include <RE/Skyrim.h>
#include <SKSE/SKSE.h>

#include <cstdint>

namespace
{
	using CallHandler = void (*)(std::int32_t, RE::GFxFunctionHandler::Params*);
	CallHandler g_callHandler = nullptr;

	using ReleaseHandler = void (*)(std::int32_t);
	ReleaseHandler g_releaseHandler = nullptr;

	using MovieHandler = void (*)(RE::GFxMovieView*, RE::GFxValue*);
	MovieHandler g_movieHandler = nullptr;

	class ManagedFunction : public RE::GFxFunctionHandler
	{
	public:
		explicit ManagedFunction(std::int32_t a_token) :
			token(a_token)
		{}

		~ManagedFunction() override
		{
			if (g_releaseHandler != nullptr)
			{
				g_releaseHandler(token);
			}
		}

		void Call(Params& a_params) override
		{
			if (g_callHandler != nullptr)
			{
				g_callHandler(token, &a_params);
			}
		}

	private:
		std::int32_t token;
	};

	bool OnMovieCreated(RE::GFxMovieView* view, RE::GFxValue* root)
	{
		if (g_movieHandler != nullptr)
		{
			g_movieHandler(view, root);
		}
		return true;
	}
}

// The call handler runs on the thread that advances the movie with the game stopped, so it may call the game directly.
// The release handler runs on the thread that releases the last reference to the function.
extern "C" __declspec(dllexport) void SF_Scaleform_SetFunctionHandlers(void (*callHandler)(std::int32_t, RE::GFxFunctionHandler::Params*),
	void (*releaseHandler)(std::int32_t))
{
	g_callHandler = callHandler;
	g_releaseHandler = releaseHandler;
}

// The function takes its own reference to the handler, so the handler is deleted with the function.
extern "C" __declspec(dllexport) void SF_Scaleform_CreateFunction(RE::GFxMovie* movie, RE::GFxValue* function, std::int32_t token)
{
	auto* handler = new ManagedFunction(token);
	movie->CreateFunction(function, handler);
	handler->Release();
}

extern "C" __declspec(dllexport) bool SF_Scaleform_SetMovieHandler(void (*handler)(RE::GFxMovieView*, RE::GFxValue*))
{
	g_movieHandler = handler;

	// Registered once, since SKSE runs the callback once per registration.
	static const bool registered = []
	{
		const SKSE::ScaleformInterface* scaleform = SKSE::GetScaleformInterface();
		return scaleform != nullptr && scaleform->Register(OnMovieCreated, "SkyrimForge");
	}();
	return registered;
}
