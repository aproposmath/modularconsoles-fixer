using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Linq;
using System.Collections.Generic;

using BepInEx.Logging;
using Mono.Cecil.Rocks;
using System;

public static class CompatibilityPatcher
{
    public static IEnumerable<string> TargetDLLs => GetDLLs();

    static CompatibilityPatcher()
    {
        System.IO.File.WriteAllText("patcher_loaded.txt", "loaded");
    }

    public static IEnumerable<string> GetDLLs()
    {
        System.IO.File.AppendAllText("patcher.log", "get dlls\n");
        yield return "Assembly-CSharp.dll";
    }

    public static void Patch(AssemblyDefinition assembly)
    {
        try
        {
            System.IO.File.AppendAllText("patcher.log", "Patch called\n");

            AddXmlSaveLoadMethod(assembly);
            AddInputHelpersMethod(assembly);
            AddConnectedDevices(assembly);
            assembly.Write("patched.dll");
        }
        catch (Exception ex)
        {
            System.IO.File.AppendAllText("patcher.log", $"Patch failed: {ex}\n");
            // print stack trace
            System.IO.File.AppendAllText("patcher.log", ex.StackTrace);
        }
    }

    private static void AddXmlSaveLoadMethod(AssemblyDefinition assembly)
    {
        var module = assembly.MainModule;
        var xmlSaveLoad = module.Types.First(t => t.Name == "XmlSaveLoad");

        if (xmlSaveLoad.Methods.Any(m =>
            m.Name == "LoadThing" &&
            m.Parameters.Count == 2))
            return;

        var thingSaveData = module.Types.First(t => t.Name == "ThingSaveData");
        var thingType = module.Types.First(t => t.Name == "Thing");

        var existingLoad = xmlSaveLoad.Methods.First(m =>
            m.Name == "Load"
            && m.Parameters.Count == 2
            && m.Parameters[0].ParameterType.FullName == thingSaveData.FullName
            && m.Parameters[1].ParameterType.MetadataType == MetadataType.Boolean
            && !m.GenericParameters.Any());

        var method = new MethodDefinition(
            "LoadThing",
            MethodAttributes.Public | MethodAttributes.Static,
            module.ImportReference(thingType));

        method.Parameters.Add(new ParameterDefinition(
            "thingData",
            ParameterAttributes.None,
            module.ImportReference(thingSaveData)));

        method.Parameters.Add(new ParameterDefinition(
            "generatesTerrain",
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


        System.IO.File.AppendAllText("patcher.log", "XMLSaveLoad Patch called\n");
    }

    private static void AddInputHelpersMethod(AssemblyDefinition assembly)
    {
        var module = assembly.MainModule;
        var inputHelpers = module.Types.First(t => t.Name == "InputHelpers");

        if (inputHelpers.Methods.Any(m =>
            m.Name == "GetCameraForwardGrid" &&
            m.Parameters.Count == 2))
            return;

        var existingMethod = inputHelpers.Methods.First(m =>
            m.Name == "GetCameraForwardGrid" &&
            m.Parameters.Count == 3);

        var vector3Type = existingMethod.ReturnType;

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
        System.IO.File.AppendAllText("patcher.log", "Camera Patch called\n");
    }

    private static void AddConnectedDevices(AssemblyDefinition assembly)
    {
        var module = assembly.MainModule;

        var smallGrid = module.Types.First(t => t.Name == "SmallGrid");

        var deviceType = module.ImportReference(
            module.Types.First(t => t.Name == "Device"));

        var listTypeDef = module.ImportReference(typeof(List<>));

        var listDevice = new GenericInstanceType(listTypeDef);
        listDevice.GenericArguments.Add(deviceType);

        var ctor = module.ImportReference(
            typeof(List<>).GetConstructor(Type.EmptyTypes));

        var fillMethod = smallGrid.Methods.First(m => m.Name == "FillConnected");

        var genericFill = new GenericInstanceMethod(fillMethod);
        genericFill.GenericArguments.Add(deviceType);
        var method = new MethodDefinition(
            "ConnectedDevices",
            MethodAttributes.Public,
            listDevice);

        var il = method.Body.GetILProcessor();
        method.Body.InitLocals = true;

        // locals
        var listVar = new VariableDefinition(listDevice);
        var countVar = new VariableDefinition(module.TypeSystem.Int32);

        method.Body.Variables.Add(listVar);
        method.Body.Variables.Add(countVar);

        // List<Device> list = new List<Device>();
        il.Emit(OpCodes.Newobj, ctor);
        il.Emit(OpCodes.Stloc, listVar);

        // int count = 0;
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Stloc, countVar);

        /*
            FillConnected<Device>(buf, ref count);
            (buffer handling depends on actual signature)
        */

        // assuming first arg is "this"
        il.Emit(OpCodes.Ldarg_0);

        // NOTE: buf handling depends on game signature — placeholder
        il.Emit(OpCodes.Ldnull);

        il.Emit(OpCodes.Ldloca_S, countVar);
        il.Emit(OpCodes.Call, genericFill);

        // return list
        il.Emit(OpCodes.Ldloc, listVar);
        il.Emit(OpCodes.Ret);

        smallGrid.Methods.Add(method);
        System.IO.File.AppendAllText("patcher.log", "ConectedDevices Patch called\n");
    }
}
