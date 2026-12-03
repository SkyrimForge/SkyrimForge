using System;
using System.Reflection;

namespace SkyrimForge.Events;

/// <summary>An <see cref="IGameEvents"/> whose events are never raised, for code that runs without the game.</summary>
// Not sealed, since DispatchProxy.Create derives the proxy type from it.
internal class EmptyGameEvents : DispatchProxy
{
    public static IGameEvents Create() => Create<IGameEvents, EmptyGameEvents>();

    // Each member of IGameEvents returns an IGameEvent<TArgs>.
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        Activator.CreateInstance(typeof(EmptyGameEvent<>).MakeGenericType(targetMethod!.ReturnType.GetGenericArguments()));

    private sealed class EmptyGameEvent<TArgs> : IGameEvent<TArgs>, ISubscription where TArgs : struct
    {
        public ISubscription Subscribe(GameEventHandler<TArgs> handler) => this;

        public ISubscription Subscribe(AsyncGameEventHandler<TArgs> handler) => this;

        public void Unsubscribe() { }
    }
}
