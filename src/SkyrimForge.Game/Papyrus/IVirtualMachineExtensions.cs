using SkyrimForge.Game;
using SkyrimForge.Game.BSScript;
using System;

namespace SkyrimForge.Papyrus;

internal static class IVirtualMachineExtensions
{
    private static void ThrowIfNotDispatched(bool dispatched, string className, string functionName)
    {
        if (!dispatched)
        {
            throw new InvalidOperationException($"The Papyrus virtual machine rejected the well-formed call to {className}.{functionName}.");
        }
    }

    // A dispatch with no bound object ends the process. An instance of a game class is bound first, as PackHandle binds one to a form passed as an argument.
    // The Papyrus VM registers a type ID for each game class and none for a script's class, even one that extends a game class.
    // A script's class is not bound, since a new instance would start at the defaults its script declares.
    private static void Bind<T>(T virtualMachine, IPapyrusObject receiver, string className, string functionName) where T : IVirtualMachine_
    {
        if (PapyrusScriptDispatcher.IsBound(receiver, className))
        {
            return;
        }
        if (!virtualMachine.GetTypeIDForScriptObject(className, out _))
        {
            throw new InvalidOperationException($"That receiver has no instance of {className} bound to it, and dispatching "
                + $"{className}.{functionName} on it would end the process. Bind one first with {nameof(PapyrusScriptDispatcher)}.{nameof(PapyrusScriptDispatcher.Bind)}.");
        }
        new PapyrusScriptDispatcher(className).Bind(receiver);
    }

    private static ulong GetHandle<T>(T virtualMachine, IPapyrusObject receiver) where T : IVirtualMachine_
    {
        if (virtualMachine.GetObjectHandlePolicy() is not { } policy)
        {
            throw new InvalidOperationException("The Papyrus virtual machine has no object handle policy, so a function has no receiver.");
        }
        if (receiver.Address == 0)
        {
            throw new InvalidOperationException("The receiver is a view over address zero, so no function can be called on it.");
        }

        ulong receiverHandle = policy.GetHandleForObject((uint)PapyrusObjectType.GetTypeId(receiver), receiver.Address);
        return receiverHandle != policy.EmptyHandle() ? receiverHandle : throw new InvalidOperationException("The Papyrus virtual machine has no handle for that receiver, so no function can be called on it.");
    }

    // Dispatching a name the Papyrus VM cannot resolve ends the process, and binding the arguments detects that first.
    extension<T>(T self) where T : IVirtualMachine_
    {
        public void DispatchStaticCall(string className, string functionName, PapyrusCallback callback)
        {
            try
            {
                callback.BindArguments(className, functionName);
            }
            catch (Exception)
            {
                callback.DeleteCallback();
                throw;
            }
            // Outside the try. The shim's smart pointer releases the callback if the Papyrus VM returns false, so deleting it here would free it twice.
            bool dispatched = self.DispatchStaticCall(className, functionName, callback.Arguments, callback.Functor);
            ThrowIfNotDispatched(dispatched, className, functionName);
        }

        public void DispatchFunctionCall(IPapyrusObject receiver, string className, string functionName, PapyrusCallback callback)
        {
            ulong receiverHandle;
            try
            {
                receiverHandle = GetHandle(self, receiver);
                callback.BindArguments(className, functionName);
                Bind(self, receiver, className, functionName);
            }
            catch (Exception)
            {
                callback.DeleteCallback();
                throw;
            }
            // Outside the try. The shim's smart pointer releases the callback if the Papyrus VM returns false, so deleting it here would free it twice.
            bool dispatched = self.DispatchMethodCall(receiverHandle, className, functionName, callback.Arguments, callback.Functor);
            ThrowIfNotDispatched(dispatched, className, functionName);
        }
    }
}
