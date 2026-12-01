using SkyrimForge.Game;
using System;
using System.Runtime.InteropServices;

namespace SkyrimForge.Papyrus;

// The type ID cannot be read from the C# type at runtime, so the generator writes the pairing into PapyrusObjectTypes.Generated.cs.
internal sealed record PapyrusObjectType(Type View, int TypeId, Func<nint, object?> CreateView)
{
    // Multiple views share a form type, so the view is checked against the form's runtime type.
    internal static PapyrusObjectType Create<TView>(FormType formType) where TView : struct =>
        new(typeof(TView), (int)formType, address => FormCasts.CastOrNull<Form, TView>(Form.FromAddress(address)));

    // PapyrusValue checks the object's class against the type ID before this builds the view.
    internal static PapyrusObjectType Create<TView>(int typeId, Func<nint, TView> fromAddress) where TView : struct =>
        new(typeof(TView), typeId, address => fromAddress(address));

    /// <summary>The IDs of the classes that are not forms follow the last form type.</summary>
    internal static bool IsForm(int typeId) => typeId < (int)FormType.Max;

    /// <summary>Returns the type ID of the object's own class, not the class a variable declares.</summary>
    internal static int GetTypeId(IPapyrusObject papyrusObject) => papyrusObject switch
    {
        { Address: 0 } => 0,
        IForm form => (int)form.GetFormType(),
        IAlias alias => (int)alias.GetVMTypeID(),
        IActiveMagicEffect => FromView(typeof(ActiveMagicEffect)).TypeId,
        _ => throw new ArgumentException($"{papyrusObject.GetType()} is not a form, a quest alias, or an active magic effect.", nameof(papyrusObject))
    };

    internal static void Write(nint variable, IPapyrusObject? value, int declaredTypeId)
    {
        if (value is not { Address: not 0 } || NativePapyrus.SF_Papyrus_FitsClass(GetTypeId(value), declaredTypeId))
        {
            NativePapyrus.SF_Papyrus_SetVariableObject(variable, value?.Address ?? 0, declaredTypeId);
            return;
        }
        throw new InvalidOperationException($"A {value.GetType().Name} cannot be written where Papyrus declares the class with type ID {declaredTypeId}, because Papyrus would read it as that class.");
    }

    internal static PapyrusObjectType FromView(Type view) => PapyrusObjectTypes.Known.TryGetValue(view, out PapyrusObjectType? objectType)
            ? objectType : throw new NotSupportedException($"{view} is not a Papyrus type. A parameter or return value is int, float, bool, string, or an IPapyrusObject view. "
                + "An IPapyrusObject view is a view over a form, a quest alias, or an active magic effect, such as ObjectReference, ReferenceAlias, or ActiveMagicEffect.");
}

internal static partial class NativePapyrus
{
    [LibraryImport(library)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool SF_Papyrus_FitsClass(int typeId, int declaredTypeId);
}
