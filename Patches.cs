using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Linq;

public static class CompatibilityPatcher
{
    public static void Patch(ModuleDefinition module)
    {
        AddXmlSaveLoadMethod(module);
        AddInputHelpersMethod(module);
    }

    private static void AddXmlSaveLoadMethod(ModuleDefinition module)
    {
        var xmlSaveLoad = module.Types.First(t => t.Name == "XmlSaveLoad");

        if (xmlSaveLoad.Methods.Any(m =>
            m.Name == "LoadThing" &&
            m.Parameters.Count == 2))
            return;

        var thingSaveData = module.Types.First(t => t.Name == "ThingSaveData");
        var thingType = module.Types.First(t => t.Name == "Thing");

        var existingLoad = xmlSaveLoad.Methods.First(m =>
            m.Name == "Load" &&
            m.Parameters.Count == 2 &&
            m.Parameters[0].ParameterType.FullName == thingSaveData.FullName &&
            m.Parameters[1].ParameterType.MetadataType == MetadataType.Boolean);

        var method = new MethodDefinition(
            "LoadThing",
            MethodAttributes.Public | MethodAttributes.Static,
            module.ImportReference(thingType));

        method.Parameters.Add(new ParameterDefinition(
            "thingData",
            ParameterAttributes.None,
            module.ImportReference(thingSaveData)));

        method.Parameters.Add(new ParameterDefinition(
            "generateTerrain",
            ParameterAttributes.Optional,
            module.TypeSystem.Boolean)
        {
            Constant = true
        });

        var il = method.Body.GetILProcessor();

        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, module.ImportReference(existingLoad));
        il.Emit(OpCodes.Ret);

        xmlSaveLoad.Methods.Add(method);
    }

    private static void AddInputHelpersMethod(ModuleDefinition module)
    {
        var inputHelpers = module.Types.First(t => t.Name == "InputHelpers");

        if (inputHelpers.Methods.Any(m =>
            m.Name == "GetCameraForwardGrid" &&
            m.Parameters.Count == 2))
            return;

        var vector3Type = module.ImportReference(
            module.Types.First(t => t.FullName == "UnityEngine.Vector3"));

        var existingMethod = inputHelpers.Methods.First(m =>
            m.Name == "GetCameraForwardGrid" &&
            m.Parameters.Count == 3);

        var method = new MethodDefinition(
            "GetCameraForwardGrid",
            MethodAttributes.Public | MethodAttributes.Static,
            vector3Type);

        method.Parameters.Add(new ParameterDefinition(
            "range",
            ParameterAttributes.None,
            module.TypeSystem.Single));

        method.Parameters.Add(new ParameterDefinition(
            "offset",
            ParameterAttributes.None,
            module.TypeSystem.Single));

        var normalVar = new VariableDefinition(vector3Type);
        method.Body.Variables.Add(normalVar);
        method.Body.InitLocals = true;

        var il = method.Body.GetILProcessor();

        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldloca_S, normalVar);
        il.Emit(OpCodes.Call, module.ImportReference(existingMethod));
        il.Emit(OpCodes.Ret);

        inputHelpers.Methods.Add(method);
    }
}
