using SkyrimForge.Events;
using SkyrimForge.Game;
using System;

namespace SkyrimForge.Menus;

/// <summary>Adds functions that this plugin implements to Scaleform movies, for their ActionScript to call.</summary>
/// <remarks>
/// <code>
/// // _root.getPlayerGold() in the movie's ActionScript calls the delegate below.
/// scaleform.Register(movie, root, "getPlayerGold", call =&gt; call.RetVal?.SetNumber(player.GetGoldAmount()));
/// </code>
/// <para>A delegate may call the game. An exception from a delegate is written to the log of the plugin that registered it.</para>
/// </remarks>
public interface IScaleformFunctionRegistrar
{
    /// <summary>Puts a function named <paramref name="name"/> on <paramref name="target"/>.</summary>
    /// <param name="movie">
    /// The movie that creates the function, which is <c>UiMovie</c> on the menu being extended.
    /// </param>
    /// <param name="target">
    /// The ActionScript object that takes the function as a member, usually the movie's <c>_root</c>.
    /// </param>
    /// <param name="name">The name ActionScript uses for it.</param>
    /// <param name="handler">
    /// The delegate that runs for each call. <c>Args.Get()</c> returns the arguments the movie passed, and writing into <c>RetVal</c> sends a value back.
    /// Leaving <c>RetVal</c> alone returns undefined.
    /// </param>
    /// <remarks>The delegate is released once nothing references the function, as after the member is deleted or the movie is destroyed.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="handler"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">Setting the member on <paramref name="target"/> returned false.</exception>
    void Register(IGFxMovie movie, GFxValue target, string name, Action<GFxFunctionHandler.Params> handler);

    /// <summary>Replaces the function named <paramref name="name"/> on <paramref name="target"/> with a delegate that can run the function it replaces.</summary>
    /// <param name="movie">The movie that contains <paramref name="target"/>, which is <c>UiMovie</c> on the menu being extended.</param>
    /// <param name="target">The ActionScript object whose member is replaced, such as a clip or a class's prototype.</param>
    /// <param name="name">The member's name.</param>
    /// <param name="handler">
    /// The delegate that runs for each call, with the call as <see cref="Register"/> passes it.
    /// Its second argument runs the replaced function with the same <c>this</c> and arguments,
    /// and writes the function's return value into <c>RetVal</c>, which the delegate may then change. Both arguments are valid only while the delegate runs.
    /// </param>
    /// <remarks>
    /// The replaced function is stored as a member of the movie's <c>_global</c> until the movie is destroyed.
    /// Wrapping the member again wraps this delegate, which then runs when the later delegate calls its second argument.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="handler"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="target"/> has no member named <paramref name="name"/> whose value is an object, as a function is,
    /// the movie's <c>_global</c> would not store the function, or setting the member on <paramref name="target"/> returned false.
    /// </exception>
    void Wrap(IGFxMovie movie, GFxValue target, string name, Action<GFxFunctionHandler.Params, Action> handler);

    /// <summary>
    /// Handles the calls a game menu's movie makes through <c>gfx.io.GameDelegate.call</c> under <paramref name="name"/>,
    /// in place of the handler the game registers for the name, if it registers one.
    /// </summary>
    /// <param name="typeName">
    /// The CommonLib name of the type that registers the name, which a view's summary states after <c>RE::</c>.
    /// It is usually the menu's, as "InventoryMenu", and is the tab's for a name a journal tab registers, as "Journal_SystemTab".
    /// </param>
    /// <param name="name">The name the movie passes.</param>
    /// <param name="handler">
    /// The delegate that runs for each call. Its second argument runs the handler this delegate displaced, which is the delegate registered before it for the same name
    /// and type, or else the game's handler, which another plugin may have replaced. The second argument does nothing if neither exists,
    /// and is valid only while the delegate runs.
    /// </param>
    /// <remarks>
    /// The registration applies to each movie the game builds for the menu afterward, until the process exits.
    /// For a name the type does not register, the menu gains the name. Naming the menu's type for a name a tab registers therefore gives the name a second handler,
    /// and the game runs only one of the two.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/>, <paramref name="name"/>, or <paramref name="handler"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="typeName"/> or <paramref name="name"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">
    /// No virtual method table of the type has an address in the running game version, the type's first table is not that of an FxDelegateHandler at the start of its objects,
    /// the calls registered with menus would number more than 256, or the type's Accept entry could not be replaced.
    /// </exception>
    void RegisterMenuCall(string typeName, string name, Action<FxDelegateArgs, Action> handler);

    /// <summary>Raised as the game finishes each movie.</summary>
    /// <remarks>
    /// The game builds a menu's movie each time the menu opens, so a function is registered again on each one.
    /// A handler may call the game, and may call <see cref="Register"/> for the movie it was given.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The running SKSE has no Scaleform interface.</exception>
    IGameEvent<ScaleformMovieCreatedEventArgs> OnMovieCreated { get; }
}
