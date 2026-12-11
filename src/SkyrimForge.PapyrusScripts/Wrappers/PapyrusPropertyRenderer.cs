using System;
using System.Collections.Generic;
using System.Linq;

namespace SkyrimForge.PapyrusScripts;

internal sealed class PapyrusPropertyRenderer(string scriptName, PapyrusTypes types, string? receiver, PapyrusAnnotations annotations, ICollection<string> methods,
    ICollection<OmittedMember> omittedMembers, IEnumerable<string> generatedNames, ScriptClass? instanceClass = null)
{
    // GlobalVariable declares a property Value, whose setter would be SetValue, and a function SetValue.
    // Each name maps to the reason a later member of that name is omitted.
    private readonly Dictionary<string, string> claimedNames = generatedNames.Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(name => name, GetClaimedReason, StringComparer.OrdinalIgnoreCase);

    // An extension block nests its members one level deeper than a class's.
    private readonly string indent = instanceClass == null ? "        " : "    ";

    private readonly string receiverArgument = instanceClass == null ? "self.Receiver" : "PapyrusReceiver";

    internal void Add(PapyrusProperty property)
    {
        ScriptType? scriptType = types.GetScriptType(property.Type);
        if (scriptType == null && types.GetValueType(property.Type) == null)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, $"no C# type corresponds to the Papyrus type {property.Type}", property.Line));
        }
        else if (PapyrusWrapperRenderer.GetUnavailableReason(instanceClass, scriptName, property.Name) is { } unavailableReason)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, unavailableReason, property.Line));
        }
        else if (scriptType != null && property.IsAuto)
        {
            AddAutoScriptProperty(property, scriptType);
        }
        else if (scriptType != null)
        {
            AddFullScriptProperty(property, scriptType);
        }
        else if (property.IsAuto)
        {
            AddAutoProperty(property);
        }
        else
        {
            AddFullProperty(property);
        }
    }

    private void AddAutoProperty(PapyrusProperty property)
    {
        string surfaceType = types.GetDispatchResultType(property.Type, entriesCanBeNone: true);
        string readExpression = $"Dispatcher.GetProperty<{surfaceType}>({receiverArgument}, \"{property.Name}\"){types.GetNullForgivingOperator(property.Type)}";

        // A scalar or object property is one C# property, since the view of each derived class converts implicitly to an object property's type.
        // An array property's setter is a method, since the getter returns an array and the setter accepts a read-only collection.
        string writeCall = $"Dispatcher.SetProperty({receiverArgument}, \"{property.Name}\", value)";
        if (property.IsWritable && PapyrusTypes.IsArray(property.Type))
        {
            AddProperty(property, surfaceType, readExpression, null);
            AddObjectOrArraySetter(property, writeCall);
            return;
        }
        AddProperty(property, surfaceType, readExpression, property.IsWritable ? writeCall : null);
    }

    /// <summary>The variable stores an instance of the script, or an array of them, which is read and written as the objects to which the instances are bound.</summary>
    private void AddAutoScriptProperty(PapyrusProperty property, ScriptType scriptType)
    {
        bool array = PapyrusTypes.IsArray(property.Type);
        string readExpression = array
            ? $"[.. Dispatcher.GetProperty<{scriptType.View}[]>({receiverArgument}, \"{property.Name}\")!.Select(receiver => {scriptType.ClassName}.GetBound(receiver))]"
            : $"Dispatcher.GetProperty<{scriptType.View}?>({receiverArgument}, \"{property.Name}\") is {{ }} receiver ? {scriptType.ClassName}.GetIfBound(receiver) : null";
        string writeCall = $"Dispatcher.SetProperty({receiverArgument}, \"{property.Name}\", {ScriptType.GetSetterReceivers(array)})";
        // An array's setter is a method, as for any Auto array property.
        AddProperty(property, scriptType.GetResultType(array), readExpression, property.IsWritable && !array ? writeCall : null);
        if (property.IsWritable && array)
        {
            AddSetterMethod(property, $"{scriptType.GetParameterType(true)}? value", writeCall);
        }
    }

    private void AddProperty(PapyrusProperty property, string surfaceType, string readExpression, string? writeCall)
    {
        if (!TryClaim(property))
        {
            return;
        }
        string declaration = CSharpFormatting.RenderSummary(property.Comment, indent) + annotations.RenderPropertyObsolete(scriptName, property, types, receiver)
            + $"{indent}public {Declare(property.Name)}{surfaceType} {PapyrusWrapperRenderer.GetIdentifier(property.Name)}";
        methods.Add(writeCall != null ? $$"""
            {{declaration}}
            {{indent}}{
            {{indent}}    get => {{readExpression}};
            {{indent}}    set => {{writeCall}};
            {{indent}}}
            """ : $"{declaration} => {readExpression};");
    }

    private void AddFullProperty(PapyrusProperty property)
    {
        string surfaceType = types.GetDispatchResultType(property.Type, entriesCanBeNone: true);
        AddFullGetter(property, surfaceType, $"Dispatcher.CallGetterAsync<{surfaceType}>({receiverArgument}, \"{property.Name}\"){types.GetNullForgivingOperator(property.Type)}");
        if (!property.IsWritable)
        {
            return;
        }
        string writeCall = $"Dispatcher.CallSetter({receiverArgument}, \"{property.Name}\", value)";
        if (PapyrusTypes.IsScalar(property.Type))
        {
            AddSetterMethod(property, $"{surfaceType} value", writeCall);
            return;
        }
        AddObjectOrArraySetter(property, writeCall);
    }

    /// <summary>The getter and setter are Papyrus functions, which take and return the objects to which the instances are bound.</summary>
    private void AddFullScriptProperty(PapyrusProperty property, ScriptType scriptType)
    {
        bool array = PapyrusTypes.IsArray(property.Type);
        AddFullGetter(property, scriptType.GetResultType(array), scriptType.ConvertResult($"Dispatcher.CallGetterAsync<{scriptType.GetDispatchType(array)}>({receiverArgument}, \"{property.Name}\")", array));
        if (property.IsWritable)
        {
            AddSetterMethod(property, $"{scriptType.GetParameterType(array)}? value", $"Dispatcher.CallSetter({receiverArgument}, \"{property.Name}\", {ScriptType.GetSetterReceivers(array)})");
        }
    }

    private void AddFullGetter(PapyrusProperty property, string resultType, string getterCall)
    {
        if (!property.IsReadable || !TryClaim(property))
        {
            return;
        }
        methods.Add($"{CSharpFormatting.RenderSummary(property.Comment, indent)}{annotations.RenderPropertyObsolete(scriptName, property, types, receiver)}"
            + $"{indent}public {Declare(property.Name)}Task<{resultType}> {PapyrusWrapperRenderer.GetIdentifier(property.Name)} => {getterCall};");
    }

    private void AddObjectOrArraySetter(PapyrusProperty property, string writeCall)
    {
        if (types.IsObject(property.Type))
        {
            AddSetterMethod(property, $"{types.GetReceiverType(property.Type)}? value", writeCall);
            return;
        }

        string element = PapyrusTypes.GetElementTypeName(property.Type);
        if (PapyrusTypes.IsScalar(element))
        {
            AddSetterMethod(property, $"IReadOnlyCollection<{PapyrusTypes.GetElementType(types.GetValueType(element)!)}>? value", writeCall);
            return;
        }

        string? constraint = types.GetInterfaceType(element);
        string entry = constraint == null ? types.GetValueType(element)! : "TObject?";
        AddSetterMethod(property, $"IReadOnlyCollection<{entry}>? value", writeCall, constraint == null ? "" : "<TObject>",
            constraint == null ? "" : $" where TObject : {constraint}");
    }

    private void AddSetterMethod(PapyrusProperty property, string parameter, string writeCall, string typeParameters = "", string constraints = "")
    {
        string setterName = "Set" + property.Name;
        if (claimedNames.TryGetValue(setterName, out string? claimedReason))
        {
            omittedMembers.Add(new OmittedMember(scriptName, setterName, claimedReason, property.Line));
            return;
        }
        if (PapyrusWrapperRenderer.GetUnavailableReason(instanceClass, scriptName, setterName) is { } unavailableReason)
        {
            omittedMembers.Add(new OmittedMember(scriptName, setterName, unavailableReason, property.Line));
            return;
        }
        claimedNames.Add(setterName, $"the generated method {setterName} writes the property {property.Name}");
        string timingRemark = property.IsAuto ? "The value is in the object's variable when this returns." : "This returns once the Papyrus virtual machine has accepted the write, which runs a frame or two later and reports nothing.";
        string summary = CSharpFormatting.RenderDocElement("summary", $"Sets {scriptName}.{property.Name}. {timingRemark}", $"{indent}/// ");
        methods.Add($"""
            {summary}
            {indent}public {Declare(setterName)}void {setterName}{typeParameters}({parameter}){constraints} => {writeCall};
            """);
    }

    /// <summary>Claims the property's name, or reports the property omitted when an earlier member claimed it.</summary>
    private bool TryClaim(PapyrusProperty property)
    {
        if (claimedNames.TryGetValue(property.Name, out string? claimedReason))
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, claimedReason, property.Line));
            return false;
        }
        claimedNames.Add(property.Name, $"the script also declares a property named {property.Name}, which is generated instead");
        return true;
    }

    private string Declare(string name) => instanceClass?.Declare(name) ?? "";

    internal static string GetClaimedReason(string name) => $"the script also declares a function or event named {name}, which is generated instead";
}
