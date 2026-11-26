using System;
using System.Collections.Generic;

namespace SkyrimForge.PapyrusScripts;

internal sealed class PapyrusPropertyRenderer(string scriptName, PapyrusTypes types, string? receiver, PapyrusAnnotations annotations, ICollection<string> methods,
    ICollection<OmittedMember> omittedMembers, IEnumerable<string> generatedNames, ScriptClass? instanceClass = null)
{
    // GlobalVariable declares a property Value, whose setter would be SetValue, and a function SetValue.
    private readonly HashSet<string> claimedNames = new(generatedNames, StringComparer.OrdinalIgnoreCase);

    // An extension block nests its members one level deeper than a class's.
    private readonly string indent = instanceClass == null ? "        " : "    ";

    private readonly string receiverArgument = instanceClass == null ? "self.Receiver" : "Receiver";

    internal void Add(PapyrusProperty property)
    {
        ScriptType? scriptType = types.GetScriptType(property.Type);
        if (receiver == null)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, $"neither {scriptName} nor a script it extends is a game class with a C# type, so the generated property would have no receiver", property.Line));
        }
        else if (scriptType == null && types.GetValueType(property.Type) == null)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, $"no C# type corresponds to the Papyrus type {property.Type}", property.Line));
        }
        else if (scriptType != null && !property.IsAuto)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, $"its type is the script {property.Type}, and only an Auto property of a script's type is generated", property.Line));
        }
        else if (PapyrusWrapperRenderer.GetUnavailableReason(instanceClass, scriptName, property.Name) is { } unavailableReason)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, unavailableReason, property.Line));
        }
        else if (scriptType != null)
        {
            AddScriptProperty(property, scriptType);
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
        string surfaceType = types.GetDispatchResultType(property.Type);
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

    /// <summary>The variable stores an instance of the script, which is read and written as the object the instance is bound to.</summary>
    private void AddScriptProperty(PapyrusProperty property, ScriptType scriptType)
    {
        string readExpression = $"Dispatcher.GetProperty<{scriptType.View}?>({receiverArgument}, \"{property.Name}\") is {{ }} receiver ? {scriptType.ClassName}.GetIfBound(receiver) : null";
        AddProperty(property, scriptType.ClassName + "?", readExpression, property.IsWritable ? $"Dispatcher.SetProperty({receiverArgument}, \"{property.Name}\", value?.Receiver)" : null);
    }

    private void AddProperty(PapyrusProperty property, string surfaceType, string readExpression, string? writeCall)
    {
        string declaration = CSharpFormatting.RenderSummary(property.Comment, indent) + annotations.RenderPropertyObsolete(scriptName, property, types, receiver)
            + $"{indent}public {Declare(property.Name)}{surfaceType} {property.Name}";
        methods.Add(writeCall == null ? $"{declaration} => {readExpression};" : $"{declaration}\n{indent}{{\n{indent}    get => {readExpression};\n{indent}    set => {writeCall};\n{indent}}}");
    }

    private void AddFullProperty(PapyrusProperty property)
    {
        string surfaceType = types.GetDispatchResultType(property.Type);
        bool claimed = claimedNames.Contains(property.Name);
        if (property.IsReadable && !claimed)
        {
            claimedNames.Add(property.Name);
            methods.Add($"{CSharpFormatting.RenderSummary(property.Comment, indent)}{annotations.RenderPropertyObsolete(scriptName, property, types, receiver)}"
                + $"{indent}public {Declare(property.Name)}Task<{surfaceType}> {property.Name} => Dispatcher.CallGetterAsync<{surfaceType}>({receiverArgument}, \"{property.Name}\"){types.GetNullForgivingOperator(property.Type)};");
        }
        else if (property.IsReadable)
        {
            omittedMembers.Add(new OmittedMember(scriptName, property.Name, $"the script also declares a function named {property.Name}, which is generated instead", property.Line));
        }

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
        string entry = constraint == null ? types.GetValueType(element)! : "TObject";
        AddSetterMethod(property, $"IReadOnlyCollection<{entry}>? value", writeCall, constraint == null ? "" : "<TObject>",
            constraint == null ? "" : $" where TObject : {constraint}");
    }

    private void AddSetterMethod(PapyrusProperty property, string parameter, string writeCall, string typeParameters = "", string constraints = "")
    {
        string setterName = "Set" + property.Name;
        if (claimedNames.Contains(setterName))
        {
            omittedMembers.Add(new OmittedMember(scriptName, setterName, $"the script also declares a function named {setterName}, which is generated instead", property.Line));
            return;
        }
        if (PapyrusWrapperRenderer.GetUnavailableReason(instanceClass, scriptName, setterName) is { } unavailableReason)
        {
            omittedMembers.Add(new OmittedMember(scriptName, setterName, unavailableReason, property.Line));
            return;
        }
        claimedNames.Add(setterName);
        string timingRemark = property.IsAuto ? "The value is in the object's variable when this returns." : "This returns once the Papyrus virtual machine has accepted the write, which runs a frame or two later and reports nothing.";
        methods.Add(CSharpFormatting.RenderDocElement("summary", $"Sets {scriptName}.{property.Name}. {timingRemark}", $"{indent}/// ") + "\n"
            + $"{indent}public {Declare(setterName)}void {setterName}{typeParameters}({parameter}){constraints} => {writeCall};");
    }

    private string Declare(string name) => instanceClass?.Declare(name) ?? "";
}
