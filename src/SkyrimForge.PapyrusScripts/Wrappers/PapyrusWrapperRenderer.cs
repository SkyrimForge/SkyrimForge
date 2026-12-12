using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SkyrimForge.PapyrusScripts;

/// <summary>
/// A game script's instance function is an extension member of PapyrusScript{T}, not of the view,
/// where Papyrus's GetName and the bound GetName would both apply to actor.GetName().
/// If the two differed only by an optional parameter, overload resolution would silently choose the dispatch.
/// </summary>
internal static class PapyrusWrapperRenderer
{
    private static readonly HashSet<string> keywords = [.. ("__arglist __makeref __reftype __refvalue abstract as base bool break byte case catch char "
        + "checked class const continue decimal default delegate do double else enum event explicit extern "
        + "false finally fixed float for foreach goto if implicit in int interface internal is lock long "
        + "namespace new null object operator out override params private protected public readonly ref return "
        + "sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' ')];

    internal static string? GetReceiverClass(PapyrusScript script, PapyrusTypes types, IReadOnlyDictionary<string, string?> parents)
    {
        var visitedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (string? current = script.Name; current != null && visitedNames.Add(current);
            current = parents.TryGetValue(current, out string? parent) ? parent : null)
        {
            if (types.GetReceiverType(current) != null)
            {
                return current;
            }
        }
        return null;
    }

    private static string GetNoReceiverReason(PapyrusScript script, IReadOnlyDictionary<string, string?> parents)
    {
        List<string> chain = [];
        for (string? current = script.Parent; current != null && !chain.Contains(current, StringComparer.OrdinalIgnoreCase); current = parents[current])
        {
            chain.Add(current);
            if (!parents.ContainsKey(current))
            {
                return $"{script.Name} extends {string.Join(", which extends ", chain)}, which is neither a game class with a C# type nor a script whose .psc is listed as AdditionalFiles";
            }
        }
        return $"neither {script.Name} nor a script it extends is a game class with a C# type";
    }

    internal static string GetClassName(string scriptName) => scriptName + "Script";

    internal static string GetIdentifier(string name)
    {
        return keywords.Contains(name) ? "@" + name : name;
    }

    internal static string GetMethodName(PapyrusFunction function)
    {
        return char.ToUpperInvariant(function.Name[0]) + function.Name.Substring(1);
    }

    // Members every class of a plugin's script declares, and members every C# object inherits.
    private static readonly HashSet<string> classMemberNames = ["Bind", "GetBound", "GetIfBound", "GetScriptObject", "FromScriptObject", "Dispatcher", "Receiver", "ReceiverOrNull", "PapyrusReceiver", "Equals", "GetHashCode", "GetType", "ToString", "MemberwiseClone", "ReferenceEquals", "Finalize"];

    internal static string? GetUnavailableReason(ScriptClass? instanceClass, string scriptName, string memberName)
    {
        if (instanceClass == null)
        {
            return null;
        }
        string className = GetClassName(scriptName);
        if (memberName == className)
        {
            return $"a C# member cannot have the name of its class, {className}";
        }
        return classMemberNames.Contains(memberName) ? $"the generated class {className} already has a member named {memberName}" : null;
    }

    /// <summary>
    /// Renders a script as a static class whose instance members extend PapyrusScript{T}, or, given <paramref name="scriptClass"/> and a script that extends a game class,
    /// as a class whose instances are bound to an object.
    /// </summary>
    internal static string? Render(PapyrusScript script, string namespaceName, PapyrusTypes types, IReadOnlyDictionary<string, string?> parents, ICollection<string> contestedNames,
        ICollection<OmittedMember> omittedMembers, ICollection<string> generatedNames, PapyrusAnnotations annotations, string generatorName, ScriptClass? scriptClass = null)
    {
        string? receiverClass = GetReceiverClass(script, types, parents);
        string? receiver = receiverClass == null ? null : types.GetReceiverType(receiverClass);
        ScriptClass? instanceClass = receiver == null ? null : scriptClass;
        HashSet<string> headings = GetHeadings(script);
        List<string> methods = [];
        List<string> staticMethods = [];

        // A run split between the wrapper and the class needs its heading above both.
        string lastOnWrapper = "";
        string lastOnClass = "";
        foreach (PapyrusFunction function in script.Functions)
        {
            if (!function.IsGlobal && receiver == null)
            {
                omittedMembers.Add(new OmittedMember(script.Name, function.Name, $"{GetNoReceiverReason(script, parents)}, so the generated function would have no receiver", function.Line));
                continue;
            }
            if (FindUnmappedType(function, types) is { } unmappedType)
            {
                omittedMembers.Add(new OmittedMember(script.Name, function.Name, $"no C# type corresponds to the Papyrus type {unmappedType}", function.Line));
                continue;
            }
            if (GetUnavailableReason(instanceClass, script.Name, GetMethodName(function)) is { } unavailableReason)
            {
                omittedMembers.Add(new OmittedMember(script.Name, function.Name, unavailableReason, function.Line));
                continue;
            }
            // Contested names concern extension members, which a script's class does not declare.
            bool onClass = function.IsGlobal || (instanceClass == null && contestedNames.Contains(function.Name));
            string comment = GetCommentText(function);
            ref string last = ref (onClass ? ref lastOnClass : ref lastOnWrapper);
            (onClass ? staticMethods : methods).Add(RenderMember(script, function, types, receiver, headings, onClass, comment == last, annotations, instanceClass));
            last = comment;
            generatedNames.Add(GetMethodName(function));
        }
        // Papyrus writes enums as constant properties. Most of their comments head a run and describe the family, so each is written as a plain comment, not a summary.
        List<string> constants = [];
        foreach (PapyrusProperty property in script.Properties.Where(property => IsConstant(property, types)))
        {
            if (GetUnavailableReason(instanceClass, script.Name, property.Name) is { } unavailableReason)
            {
                omittedMembers.Add(new OmittedMember(script.Name, property.Name, unavailableReason, property.Line));
                continue;
            }
            if (generatedNames.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
            {
                omittedMembers.Add(new OmittedMember(script.Name, property.Name, PapyrusPropertyRenderer.GetClaimedReason(property.Name), property.Line));
                continue;
            }
            constants.Add(RenderHeading(property.Comment, "    ") + $"    public {instanceClass?.Declare(property.Name)}const {types.GetValueType(property.Type)} {GetIdentifier(property.Name)} = {RenderLiteral(property.Type, property.Value, types)};");
        }
        var propertyRenderer = new PapyrusPropertyRenderer(script.Name, types, receiver, annotations, methods, omittedMembers, generatedNames, instanceClass);
        foreach (PapyrusProperty property in script.Properties.Where(property => !IsConstant(property, types)))
        {
            if (receiver == null)
            {
                omittedMembers.Add(new OmittedMember(script.Name, property.Name, $"{GetNoReceiverReason(script, parents)}, so the generated property would have no receiver", property.Line));
                continue;
            }
            propertyRenderer.Add(property);
        }
        if (instanceClass == null && methods.Count == 0 && staticMethods.Count == 0 && constants.Count == 0)
        {
            return null;
        }

        List<string> usings = ["SkyrimForge.Game", "System.Threading.Tasks"];

        if (namespaceName != "SkyrimForge.Papyrus")
        {
            usings.Add("SkyrimForge.Papyrus");
        }
        if (methods.Concat(staticMethods).Any(member => member.IndexOf("IReadOnlyCollection<", StringComparison.Ordinal) >= 0))
        {
            usings.Add("System.Collections.Generic");
        }
        if (methods.Concat(staticMethods).Any(member => member.IndexOf(".Select(", StringComparison.Ordinal) >= 0))
        {
            usings.Add("System.Linq");
        }
        if (methods.Concat(staticMethods).Any(member => member.IndexOf("[Obsolete(", StringComparison.Ordinal) >= 0
            || member.IndexOf("ArgumentOutOfRangeException", StringComparison.Ordinal) >= 0))
        {
            usings.Add("System");
        }
        string directives = CSharpFormatting.RenderDirectives(usings);
        string? constraint = receiverClass == null ? null : types.GetInterfaceType(receiverClass);
        string className = GetClassName(script.Name);
        // Partial, so the plugin can add members and interfaces to it.
        string baseList = instanceClass?.BaseClassName is { } baseClassName ? $" : {baseClassName}" : "";
        string declaration = instanceClass == null ? $"static class {className}" : $"partial class {className}{baseList}";
        string body = instanceClass == null
            ? RenderBlock(script.Name, methods, staticMethods, constants, constraint, receiver)
            : RenderClassBlock(script.Name, instanceClass, methods, staticMethods, constants, receiver!, types.GetValueType(receiverClass!)!);
        return $$"""
            // Generated by {{generatorName}} from {{script.Name}}.psc. Do not edit.
            #nullable enable
            {{directives}}
            namespace {{namespaceName}};

            /// <summary>
            /// Functions and comments from {{script.Name}}.psc.{{RenderPreamble(script)}}
            /// </summary>
            public {{declaration}}
            {
            {{body}}
            }

            """;
    }

    private static string RenderPreamble(PapyrusScript script) => script.Comment.Count == 0 ? "" : $"""

        /// <para>
        {string.Join("\n", script.Comment.Select(line => CSharpFormatting.RenderDocLines(CSharpFormatting.EscapeXml(line), "/// ")))}
        /// </para>
        """;

    private static string RenderDispatcher(string scriptName, string hidingModifier) => $$"""
            /// <summary>The dispatcher that binds this script to an object and calls the functions and properties that have no generated member.</summary>
            public static {{hidingModifier}}PapyrusScriptDispatcher Dispatcher { get; } = new PapyrusScriptDispatcher("{{scriptName}}");
        """;

    private static string RenderBlock(string scriptName, List<string> methods, IEnumerable<string> staticMethods, IEnumerable<string> constants, string? constraint, string? receiver)
    {
        List<string> parts = [RenderDispatcher(scriptName, ""), .. constants];
        if (methods.Count > 0)
        {
            string header = constraint != null ? $"extension<T>(PapyrusScript<T> self) where T : {constraint}" : $"extension(PapyrusScript<{receiver}> self)";
            string members = string.Join("\n\n", methods);
            parts.Add($$"""
                    {{header}}
                    {
                {{members}}
                    }
                """);
        }
        parts.AddRange(staticMethods);
        return string.Join("\n\n", parts);
    }

    /// <summary>A derived class declares no receiver of its own, and hides the static members of its base class, which have the same names and parameters.</summary>
    private static string RenderClassBlock(string scriptName, ScriptClass instanceClass, IEnumerable<string> methods, IEnumerable<string> staticMethods, IEnumerable<string> constants,
        string receiverType, string receiverView)
    {
        string className = GetClassName(scriptName);
        List<string> parts = [RenderDispatcher(scriptName, instanceClass.Declare("Dispatcher"))];
        if (instanceClass.BaseClassName == null)
        {
            parts.Add($$"""
                    // The object to which this instance is bound, or the script object passed to FromScriptObject.
                    private protected IPapyrusReceiver PapyrusReceiver { get; }

                    /// <summary>The object to which this instance of {{scriptName}} is bound.</summary>
                    /// <exception cref="System.InvalidOperationException"><see cref="ReceiverOrNull"/> is <c>null</c>.</exception>
                    /// <exception cref="System.ObjectDisposedException">The instance was returned by FromScriptObject, and its script object was released.</exception>
                    public {{receiverType}} Receiver => ReceiverOrNull
                        ?? throw new System.InvalidOperationException("The script object this instance calls is bound to no {{receiverView}}, so it has no Receiver. This is the case once the game has unbound it, and for an item in a container that has no reference.");

                    /// <summary>
                    /// The object to which this instance of {{scriptName}} is bound,
                    /// or <c>null</c> if FromScriptObject returned the instance and <see cref="PapyrusScriptObject.GetBoundObject{T}"/> returns <c>null</c> for its script object.
                    /// </summary>
                    /// <exception cref="System.ObjectDisposedException">The instance was returned by FromScriptObject, and its script object was released.</exception>
                    public {{receiverType}}? ReceiverOrNull => PapyrusReceiver is {{receiverType}} receiver ? receiver
                        : ((PapyrusScriptObject)PapyrusReceiver).GetBoundObject<{{receiverView}}>();

                    private protected {{className}}(IPapyrusReceiver receiver) => PapyrusReceiver = receiver;
                """);
        }
        else
        {
            parts.Add($$"""
                    private protected {{className}}(IPapyrusReceiver receiver) : base(receiver)
                    {
                    }
                """);
        }
        parts.Add(RenderBindMembers(scriptName, instanceClass, className, receiverType));
        parts.AddRange(constants);
        parts.AddRange(methods);
        parts.AddRange(staticMethods);
        return string.Join("\n\n", parts);
    }

    private static string RenderBindMembers(string scriptName, ScriptClass instanceClass, string className, string receiverType) => $$"""
            /// <summary>Binds {{scriptName}} to <paramref name="receiver"/>, unless it or a script that extends it is bound already, and returns the bound instance.</summary>
            /// <inheritdoc cref="PapyrusScriptDispatcher.Bind(IPapyrusObject)" path="/remarks"/>
            /// <inheritdoc cref="PapyrusScriptDispatcher.Bind(IPapyrusObject)" path="/exception"/>
            public static {{instanceClass.Declare("Bind")}}{{className}} Bind({{receiverType}} receiver)
            {
                Dispatcher.Bind(receiver);
                return new {{className}}(receiver);
            }

            /// <summary>Returns the instance of {{scriptName}}, or of a script that extends it, bound to <paramref name="receiver"/>, and throws if none is bound.</summary>
            /// <inheritdoc cref="PapyrusScriptDispatcher.IsBoundTo(IPapyrusObject)" path="/remarks"/>
            /// <inheritdoc cref="PapyrusScriptDispatcher.ThrowIfNotBoundTo(IPapyrusObject)" path="/exception"/>
            public static {{instanceClass.Declare("GetBound")}}{{className}} GetBound({{receiverType}} receiver)
            {
                Dispatcher.ThrowIfNotBoundTo(receiver);
                return new {{className}}(receiver);
            }

            /// <summary>Returns the instance of {{scriptName}}, or of a script that extends it, bound to <paramref name="receiver"/>, or <c>null</c> if none is bound.</summary>
            /// <inheritdoc cref="PapyrusScriptDispatcher.IsBoundTo(IPapyrusObject)" path="/remarks"/>
            /// <inheritdoc cref="PapyrusScriptDispatcher.IsBoundTo(IPapyrusObject)" path="/exception"/>
            public static {{instanceClass.Declare("GetIfBound")}}{{className}}? GetIfBound({{receiverType}} receiver) => Dispatcher.IsBoundTo(receiver) ? new {{className}}(receiver) : null;

            /// <summary>
            /// Retains the script object of {{scriptName}}, or of a script that extends it, bound to <paramref name="receiver"/>,
            /// or returns <c>null</c> if none is bound.
            /// </summary>
            /// <inheritdoc cref="PapyrusScriptDispatcher.GetScriptObject(IPapyrusObject)" path="/remarks"/>
            /// <inheritdoc cref="PapyrusScriptDispatcher.IsBoundTo(IPapyrusObject)" path="/exception"/>
            public static {{instanceClass.Declare("GetScriptObject")}}PapyrusScriptObject? GetScriptObject({{receiverType}} receiver) => Dispatcher.GetScriptObject(receiver);

            /// <summary>
            /// Returns an instance of {{scriptName}} whose functions and properties are called on <paramref name="scriptObject"/>,
            /// an instance of {{scriptName}} or of a script that extends it.
            /// The calls run on the script object even once the game has unbound it from its object,
            /// as the game unbinds an active magic effect's scripts before their OnEffectFinish runs.
            /// </summary>
            /// <inheritdoc cref="PapyrusScriptDispatcher.ThrowIfNotInstance(PapyrusScriptObject)" path="/exception"/>
            public static {{instanceClass.Declare("FromScriptObject")}}{{className}} FromScriptObject(PapyrusScriptObject scriptObject)
            {
                Dispatcher.ThrowIfNotInstance(scriptObject);
                return new {{className}}(scriptObject);
            }
        """;

    private static string? FindUnmappedType(PapyrusFunction function, PapyrusTypes types)
    {
        if (function.ReturnType != null && !IsMapped(function.ReturnType, types))
        {
            return function.ReturnType;
        }
        return function.Parameters.FirstOrDefault(parameter => !IsMapped(parameter.Type, types))?.Type;
    }

    private static bool IsMapped(string papyrusType, PapyrusTypes types) => types.GetValueType(papyrusType) != null || types.GetScriptType(papyrusType) != null;

    /// <summary>An instance of a plugin's script is passed as the object to which it is bound.</summary>
    private static string RenderArgument(PapyrusScript script, PapyrusFunction function, PapyrusParameter parameter, PapyrusTypes types, PapyrusAnnotations annotations)
    {
        string name = GetIdentifier(parameter.Name);
        if (types.GetScriptType(parameter.Type) == null)
        {
            return name;
        }
        return ScriptType.GetReceivers(name, PapyrusTypes.IsArray(parameter.Type), IsDeclaredOptional(parameter, types) || AcceptsNone(script, function, parameter, types, annotations));
    }

    /// <summary>
    /// An event's object parameter accepts None, which the game passes to some event parameters, such as akItemReference of OnItemAdded for an item that is not persistent.
    /// No event of the game's or SKSE's scripts declares an array parameter, so an array parameter follows the rule for a function's.
    /// </summary>
    private static bool AcceptsNone(PapyrusScript script, PapyrusFunction function, PapyrusParameter parameter, PapyrusTypes types, PapyrusAnnotations annotations) =>
        (function.IsEvent && !PapyrusTypes.IsArray(parameter.Type) && types.CanBeNone(parameter.Type)) || annotations.AcceptsNone(script.Name, function, parameter);

    private static string RenderMember(PapyrusScript script, PapyrusFunction function, PapyrusTypes types, string? receiver, ICollection<string> headings, bool onClass, bool repeated, PapyrusAnnotations annotations, ScriptClass? instanceClass)
    {
        (Dictionary<int, string> typeParametersByIndex, string constraints) = GetTypeParameters(function, types);
        int requiredCount = function.Parameters.Count - CountDefaulted(function, types);
        IEnumerable<string> parameterList = function.Parameters.Select((parameter, i) =>
            $"{RenderParameterType(function, parameter, types, typeParametersByIndex.TryGetValue(i, out string? typeParameter) ? typeParameter : null, AcceptsNone(script, function, parameter, types, annotations))} {GetIdentifier(parameter.Name)}"
            + (i < requiredCount ? "" : $" = {GetParameterDefault(parameter, types)}"));
        string parameters = string.Join(", ", onClass && !function.IsGlobal ? parameterList.Prepend($"{receiver} self") : parameterList);
        string typeParameters = typeParametersByIndex.Count == 0 ? "" : $"<{string.Join(", ", typeParametersByIndex.Values)}>";
        string? resultType = function.ReturnType == null ? null : GetResultType(script, function, types, annotations);
        ScriptType? returnedScript = function.ReturnType == null ? null : types.GetScriptType(function.ReturnType);
        string typeArgument = resultType == null ? "" : $"<{returnedScript?.GetDispatchType(PapyrusTypes.IsArray(function.ReturnType)) ?? resultType}>";
        string hidingModifier = instanceClass?.Declare(GetMethodName(function)) ?? "";

        List<string> arguments = [];
        if (!function.IsGlobal)
        {
            arguments.Add(onClass ? "self" : instanceClass != null ? "PapyrusReceiver" : "self.Receiver");
        }
        arguments.Add($"\"{function.Name}\"");
        if (function.Parameters.Count > 0)
        {
            arguments.Add("new PapyrusArguments()" + string.Concat(function.Parameters.Select(parameter => $".Add({RenderArgument(script, function, parameter, types, annotations)})")));
        }

        // An extension block nests its members one level deeper than a class's.
        string indent = onClass || instanceClass != null ? "    " : "        ";
        // PapyrusArguments records the arguments and the call allocates them, so building the arguments throws only usage errors, and the task is returned directly.
        List<string> arrayNames = [.. function.Parameters.Where(parameter => PapyrusTypes.IsArray(parameter.Type)).Select(parameter => GetIdentifier(parameter.Name))];
        string call = $"Dispatcher.CallAsync{typeArgument}({string.Join(", ", arguments)})";
        string body = returnedScript != null ? returnedScript.ConvertResult(call, PapyrusTypes.IsArray(function.ReturnType)) : call + types.GetNullForgivingOperator(function.ReturnType);
        return (repeated ? "" : RenderSummary(function, headings, indent))
            + (function.IsEvent ? CSharpFormatting.RenderDocElement("remarks",
                "Calls the event as a function, as Papyrus code can, which runs it in this script alone and not in the other scripts bound to the object.", $"{indent}/// ") + "\n" : "")
            + annotations.RenderNote(script.Name, function, indent)
            + RenderArrayLengthException(arrayNames, indent)
            + (IsDeprecated(function) ? RenderPapyrusDeprecation(script, function, types, indent)
                : annotations.RenderFunctionObsolete(script, function, types, receiver, onClass, typeParametersByIndex, constraints, indent))
            + $"{indent}public {(onClass ? "static " : "")}{hidingModifier}{(resultType == null ? "Task" : $"Task<{resultType}>")} "
            + $"{GetMethodName(function)}{typeParameters}({parameters}){constraints} => {body};";
    }

    private static string RenderArrayLengthException(IReadOnlyList<string> arrayNames, string indent)
    {
        if (arrayNames.Count == 0)
        {
            return "";
        }
        string[] references = [.. arrayNames.Select(name => $"<paramref name=\"{name.TrimStart('@')}\"/>")];
        string last = references[references.Length - 1];
        string subject = references.Length switch
        {
            1 => last,
            2 => $"{references[0]} or {last}",
            _ => $"{string.Join(", ", references.Take(references.Length - 1))}, or {last}"
        };
        return CSharpFormatting.RenderDocElement("exception", $"{subject} has more than 128 entries.", $"{indent}/// ", attributes: " cref=\"ArgumentOutOfRangeException\"") + "\n";
    }

    // "int Property Foo = 5 Auto" is a variable with a starting value, so only a property that cannot be written is constant.
    private static bool IsConstant(PapyrusProperty property, PapyrusTypes types)
    {
        return !property.IsWritable && RenderLiteral(property.Type, property.Value, types) != null;
    }

    private const string deprecatedDiagnosticId = "SF0003";

    // The pattern matches capitals only, since Spell.psc writes "will likely be deprecated" of a function it has not deprecated. SKSE spells it DEPRECIATED.
    private static readonly Regex deprecationPattern = new(@"\bDEPRECI?ATED\b", RegexOptions.Compiled);

    private static readonly Regex forwardingCallPattern = new(@"^(?:return\s+)?(?:(\w+)\s*\.\s*)?(\w+)\s*\(([^()]*)\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool IsDeprecated(PapyrusFunction function) => function.Comment.Any(deprecationPattern.IsMatch);

    private static string RenderPapyrusDeprecation(PapyrusScript script, PapyrusFunction function, PapyrusTypes types, string indent)
    {
        string message = GetForwardTarget(script, function, types) is { } target
            ? $"{script.Name}.psc deprecates {GetMethodName(function)}, which calls {GetMethodName(target)} with the same arguments. Use {GetMethodName(target)} instead."
            : $"{script.Name}.psc deprecates {GetMethodName(function)}.";
        return $"{indent}[Obsolete(\"{message}\", DiagnosticId = \"{deprecatedDiagnosticId}\")]\n";
    }

    private static PapyrusFunction? GetForwardTarget(PapyrusScript script, PapyrusFunction function, PapyrusTypes types)
    {
        if (function.Body.Count == 1 && forwardingCallPattern.Match(function.Body[0]) is { Success: true } call
            && (!call.Groups[1].Success || call.Groups[1].Value.Equals(script.Name, StringComparison.OrdinalIgnoreCase))
            && call.Groups[3].Value.Split(',').Select(argument => argument.Trim()).Where(argument => argument.Length > 0)
                .SequenceEqual(function.Parameters.Select(parameter => parameter.Name), StringComparer.OrdinalIgnoreCase))
        {
            return script.Functions.FirstOrDefault(candidate => candidate.Name.Equals(call.Groups[2].Value, StringComparison.OrdinalIgnoreCase)
                && candidate.IsGlobal == function.IsGlobal && candidate.Parameters.Count == function.Parameters.Count && FindUnmappedType(candidate, types) == null);
        }
        return null;
    }

    /// <summary>A view is a struct, so a collection of one does not convert to a collection of its interface by variance.</summary>
    private static (Dictionary<int, string> Named, string Constraints) GetTypeParameters(PapyrusFunction function, PapyrusTypes types)
    {
        Dictionary<int, string> typeParametersByIndex = [];
        string constraints = "";
        for (int i = 0; i < function.Parameters.Count; i++)
        {
            string papyrusType = function.Parameters[i].Type;

            // A type parameter appearing only in an omitted parameter cannot be inferred, so GetAllArmor("Skyrim.esm") would be CS0411.
            if (PapyrusTypes.IsArray(papyrusType) && !IsDeclaredOptional(function.Parameters[i], types) && types.GetInterfaceType(PapyrusTypes.GetElementTypeName(papyrusType)) is { } constraint)
            {
                string name = typeParametersByIndex.Count == 0 ? "TObject" : $"TObject{typeParametersByIndex.Count + 1}";
                typeParametersByIndex[i] = name;
                constraints += $" where {name} : {constraint}";
            }
        }
        return (typeParametersByIndex, constraints);
    }

    private static string RenderSummary(PapyrusFunction function, ICollection<string> headings, string indent)
    {
        if (function.Comment.Count == 0)
        {
            return "";
        }

        if (headings.Contains(GetCommentText(function)))
        {
            return RenderHeading(function.Comment, indent);
        }
        return CSharpFormatting.RenderSummary(function.Comment, indent);
    }

    /// <summary>Plain comment lines, since a summary would attach the heading to the first member alone.</summary>
    private static string RenderHeading(IEnumerable<string> comment, string indent)
    {
        return string.Concat(comment.Select(line => $"{indent}// {line}\n"));
    }

    private static HashSet<string> GetHeadings(PapyrusScript script)
    {
        return [.. script.Functions.Zip(script.Functions.Skip(1), (first, second) => (First: first, Second: second))
            .Where(pair => pair.First.Comment.Count > 0 && GetCommentText(pair.First) == GetCommentText(pair.Second))
            .Select(pair => GetCommentText(pair.First))];
    }

    private static string GetCommentText(PapyrusFunction function) => string.Join("\n", function.Comment);

    private static int CountDefaulted(PapyrusFunction function, PapyrusTypes types) =>
        function.Parameters.Reverse().TakeWhile(parameter => GetParameterDefault(parameter, types) != null).Count();


    private static string? RenderLiteral(string papyrusType, string? declaredDefault, PapyrusTypes types)
    {
        if (declaredDefault == null)
        {
            return null;
        }
        return types.GetValueType(papyrusType) switch
        {
            "int" => RenderIntegerLiteral(declaredDefault),
            "float" => float.TryParse(declaredDefault, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? declaredDefault + "f" : null,
            "bool" => declaredDefault.Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" : declaredDefault.Equals("false", StringComparison.OrdinalIgnoreCase) ? "false" : null,
            "string" => declaredDefault.Length >= 2 && declaredDefault.StartsWith("\"", StringComparison.Ordinal) && declaredDefault.EndsWith("\"", StringComparison.Ordinal) ? declaredDefault : null,
            _ => null
        };
    }

    private static string? RenderIntegerLiteral(string value)
    {
        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        {
            return value;
        }
        // HexNumber would also allow whitespace, which the returned C# literal cannot contain.
        if (!value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || !uint.TryParse(value.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint bits))
        {
            return null;
        }
        return bits <= int.MaxValue ? value : $"unchecked((int){value})";
    }

    private static string GetResultType(PapyrusScript script, PapyrusFunction function, PapyrusTypes types, PapyrusAnnotations annotations)
    {
        if (types.GetScriptType(function.ReturnType!) is { } scriptType)
        {
            return scriptType.GetResultType(PapyrusTypes.IsArray(function.ReturnType));
        }
        // A function written in Papyrus can return an array with None entries, and so can a native function for which ReturnsNoneEntries is true.
        return types.GetDispatchResultType(function.ReturnType!, PapyrusTypes.IsArray(function.ReturnType) && (!function.IsNative || annotations.ReturnsNoneEntries(script.Name, function)));
    }

    /// <summary>
    /// Papyrus accepts None for any object or array, but an unmarked null is likelier a caller's mistake,
    /// so a parameter is nullable only if the script defaults it to None or <paramref name="acceptsNone"/> is true.
    /// An entry typed as a game class's interface is nullable for a function written in Papyrus,
    /// since a view is a struct and None can be written to such an array only as a <c>null</c> entry.
    /// A native function's entries are not, since its code may not check an entry for None.
    /// </summary>
    internal static string RenderParameterType(PapyrusFunction function, PapyrusParameter parameter, PapyrusTypes types, string? typeParameter, bool acceptsNone)
    {
        string declaration;
        if (types.GetScriptType(parameter.Type) is { } scriptType)
        {
            declaration = scriptType.GetParameterType(PapyrusTypes.IsArray(parameter.Type));
        }
        else if (PapyrusTypes.IsArray(parameter.Type))
        {
            string element = PapyrusTypes.GetElementTypeName(parameter.Type);
            string? interfaceEntry = typeParameter ?? types.GetInterfaceType(element);
            declaration = $"IReadOnlyCollection<{(interfaceEntry == null ? PapyrusTypes.GetElementType(types.GetValueType(element)!) : function.IsNative ? interfaceEntry : interfaceEntry + "?")}>";
        }
        else
        {
            declaration = types.GetReceiverType(parameter.Type) ?? types.GetValueType(parameter.Type)!;
        }
        return IsDeclaredOptional(parameter, types) || acceptsNone ? declaration + "?" : declaration;
    }

    private static bool IsDeclaredOptional(PapyrusParameter parameter, PapyrusTypes types)
    {
        return string.Equals(parameter.DefaultValue, "None", StringComparison.OrdinalIgnoreCase) && types.CanBeNone(parameter.Type);
    }

    /// <summary>
    /// Separate from <see cref="RenderLiteral"/>, which <see cref="IsConstant"/> also calls, so an AutoReadOnly object property declared None does not become a const.
    /// </summary>
    private static string? GetParameterDefault(PapyrusParameter parameter, PapyrusTypes types)
    {
        return IsDeclaredOptional(parameter, types) ? "null" : RenderLiteral(parameter.Type, parameter.DefaultValue, types);
    }
}
