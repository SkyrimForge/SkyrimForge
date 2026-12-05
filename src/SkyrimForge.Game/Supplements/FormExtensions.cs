using System;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="Form"/> and <see cref="IForm"/>.</summary>
public static class FormExtensions
{
    // Declared on Form rather than on every IForm, since ObjectReferenceBindings declares this member for every IObjectReference, and two would make the call ambiguous.
    extension(Form form)
    {
        /// <summary>Determines whether the form has <paramref name="keyword"/>, as Papyrus's Form.HasKeyword does.</summary>
        /// <returns><c>true</c> if the form has the keyword. A form of a type with no keywords returns <c>false</c>.</returns>
        /// <remarks>Convert a view whose type declares no HasKeyword, such as Armor, to <see cref="Form"/> first. Call on the game's thread.</remarks>
        public bool HasKeyword<TKeyword>(TKeyword keyword) where TKeyword : IKeyword =>
            form.AsBGSKeywordForm()?.HasKeyword(keyword) ?? form.AsReference()?.HasKeyword(keyword) ?? false;
    }

    extension(Form)
    {
        /// <summary>Gets the form with <paramref name="editorId"/>.</summary>
        /// <param name="editorId">The editor ID.</param>
        /// <returns>The form.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="editorId"/> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">No form has <paramref name="editorId"/>.</exception>
        /// <remarks>
        /// The game retains editor IDs only for keywords and a few other form types.
        /// <see cref="FormBindings.LookupByEditorID(string)"/> returns null instead of throwing.
        /// </remarks>
        public static Form GetByEditorId(string editorId)
        {
            ArgumentNullException.ThrowIfNull(editorId);
            return Form.LookupByEditorID(editorId)
                ?? throw new InvalidOperationException($"No form has the editor ID \"{editorId}\". The game retains editor IDs only for keywords and a few other form types.");
        }

        /// <summary>Gets the form with <paramref name="editorId"/> as a <typeparamref name="TForm"/>.</summary>
        /// <param name="editorId">The editor ID.</param>
        /// <returns>The form.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="editorId"/> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">No form has <paramref name="editorId"/>, or the form is not a <typeparamref name="TForm"/>.</exception>
        /// <exception cref="ArgumentException"><see cref="FormCasts"/> declares no cast to <typeparamref name="TForm"/>.</exception>
        /// <remarks>
        /// The game retains editor IDs only for keywords and a few other form types.
        /// <see cref="FormBindings.LookupByEditorID(string)"/> returns null instead of throwing.
        /// </remarks>
        public static TForm GetByEditorId<TForm>(string editorId) where TForm : struct, IForm =>
            FormCasts.CastOrNull<Form, TForm>(Form.GetByEditorId(editorId))
                ?? throw new InvalidOperationException($"The editor ID \"{editorId}\" resolves to a form that is not a {typeof(TForm).Name}.");
    }

    extension<TForm>(TForm form) where TForm : struct, IForm
    {
        /// <summary>The form's ID, declared as the form's view type.</summary>
        public FormId<TForm> FormId => new(form.FormID);

        /// <summary>The form's ID within the file that declares it, which does not change with the load order, or <c>null</c> for a form created at runtime.</summary>
        public FileFormId<TForm>? FileFormId => form.GetFile(0) is { } file ? new(file.FileName, form.GetLocalFormID()) : null;
    }

    // The receiver is not generic, because explicit type arguments on a member of a generic extension block must include the block's type arguments.
    extension(IForm form)
    {
        /// <summary>Does not check that the form is a <typeparamref name="TView"/>.</summary>
        internal FormId<TView> GetFormId<TView>() where TView : struct, IForm => new(form.FormID);
    }
}
