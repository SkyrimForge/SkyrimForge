using System;

namespace SkyrimForge.Game;

internal static class RuntimeForms
{
    // The game assigns created forms ascending IDs from FF000800. A save can record Papyrus script bindings for such an ID whose form it does not contain,
    // and a form created before the load that has that ID is then bound to those scripts. SkyrimForge assigns its forms descending IDs from FF3FFFFF,
    // the highest created form ID a save can encode, which the game's allocator reaches only after about four million created forms.
    private static uint nextFormId = 0xFF3FFFFF;

    // The game creates forms only once its data has loaded.
    internal static Form Create(FormType type) =>
        Claim(IFormFactory.GetFormFactoryByType(type)?.Create() ?? throw new InvalidOperationException($"The game's form factory created no {type}."));

    // Assigns a form the game created SkyrimForge's next ID and sets kTemporary, so the game records no change to the form and no save contains it.
    internal static TForm Claim<TForm>(TForm form) where TForm : struct, IForm
    {
        while (Form.LookupByID(nextFormId) != null)
        {
            nextFormId--;
        }
        // true releases the ID the game assigned. SetFormID changes only the ID field of a form that states kTemporary, not the game's form map, so the flag is set afterwards.
        form.SetFormID(nextFormId--, true);
        SetTemporary(form, true);
        return form;
    }

    internal static void SetTemporary<TForm>(TForm form, bool temporary) where TForm : struct, IForm
    {
        const uint temporaryFlag = (uint)Form.RecordFlags.RecordFlag.kTemporary;
        form.FormFlags = temporary ? form.FormFlags | temporaryFlag : form.FormFlags & ~temporaryFlag;
    }
}
