using System.Security.Cryptography;
using System.Text;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Writer;

namespace OnyxAim.Patcher;

internal static class Program
{
    private const string NewName = "OnyxAim";
    private const string NewVersion = "1.0.0";
    private const string HelperAssembly = "OnyxAim.License";

    private static readonly Dictionary<(int R, int G, int B), (int R, int G, int B)> ColorMap = new()
    {
        // Theme tokens (dark onyx + amber accent)
        [(5, 7, 6)] = (6, 6, 8),
        [(11, 14, 12)] = (11, 11, 14),
        [(17, 21, 19)] = (17, 17, 21),
        [(24, 29, 26)] = (23, 23, 28),
        [(31, 36, 34)] = (34, 34, 41),
        [(56, 189, 248)] = (245, 158, 11),
        [(2, 132, 199)] = (180, 83, 9),
        [(18, 36, 44)] = (42, 30, 11),
        [(125, 211, 252)] = (253, 224, 71),
        [(156, 163, 175)] = (161, 161, 170),
        [(124, 132, 128)] = (138, 138, 148),
        [(227, 230, 223)] = (244, 244, 245),
        [(245, 158, 11)] = (251, 191, 36),
        [(42, 48, 45)] = (46, 46, 54),
        // Legacy blue WinForms dialogs
        [(59, 130, 246)] = (245, 158, 11),
        [(17, 27, 46)] = (42, 30, 11),
        [(16, 24, 40)] = (21, 21, 26),
        [(16, 22, 36)] = (23, 23, 28),
        [(10, 15, 25)] = (10, 10, 13),
        [(7, 11, 19)] = (6, 6, 8),
        [(24, 36, 58)] = (46, 46, 54),
        [(0, 16, 24)] = (17, 14, 8),
        [(100, 116, 139)] = (63, 63, 70),
        [(148, 163, 184)] = (161, 161, 170),
        [(96, 165, 250)] = (251, 191, 36),
        [(147, 197, 253)] = (252, 211, 77),
        [(191, 219, 254)] = (253, 230, 138),
        [(219, 234, 254)] = (254, 243, 199),
    };

    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            if (args.Length >= 1 && args[0] == "--dump")
            {
                Dump(args[1], args.Length > 2 ? args[2] : null);
                return 0;
            }
            if (args.Length < 5)
            {
                Console.Error.WriteLine("usage: Patcher <input-main.dll> <input-runtime.dll> <output-main.dll> <output-runtime.dll> <icon.ico>");
                return 2;
            }
            Patch(args[0], args[1], args[2], args[3], args[4], args.Contains("--no-admin"));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("PATCH FAILED: " + ex);
            return 1;
        }
    }

    private static void Dump(string path, string? typeName)
    {
        using ModuleDefMD mod = ModuleDefMD.Load(path, new ModuleCreationOptions { TryToLoadPdbFromDisk = false });
        Console.WriteLine($"Module {mod.Name} asm {mod.Assembly?.FullName}");
        IEnumerable<TypeDef> types = typeName == null ? mod.GetTypes() : mod.GetTypes().Where(t => t.FullName == typeName || t.Name == typeName);
        foreach (TypeDef t in types)
        {
            Console.WriteLine($"TYPE {t.FullName} attrs={t.Attributes} base={t.BaseType?.FullName}");
            foreach (FieldDef f in t.Fields) Console.WriteLine($"  FIELD {f.Name} : {f.FieldType} attrs={f.Attributes}");
            foreach (MethodDef m in t.Methods)
            {
                Console.WriteLine($"  METHOD {m.Name} sig={m.MethodSig} attrs={m.Attributes} rva={m.RVA:X}");
                if (typeName != null && m.HasBody)
                {
                    foreach (Instruction ins in m.Body.Instructions)
                        Console.WriteLine($"      {ins.Offset:X4}: {ins.OpCode} {FormatOperand(ins.Operand)}");
                }
            }
        }
    }

    private static string FormatOperand(object? op)
    {
        if (op is Instruction target) return "IL_" + target.Offset.ToString("X4");
        if (op is IMethod m) return m.FullName;
        if (op is IField f) return f.FullName;
        if (op is string s) return "\"" + s.Replace("\n", "\\n") + "\"";
        if (op is byte[] b) return "bytes[" + b.Length + "]";
        return op?.ToString() ?? "";
    }

    private static void Patch(string inputMain, string inputRuntime, string outputMain, string outputRuntime, string iconPath, bool testNoAdmin = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputMain))!);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputRuntime))!);

        byte[] iconBytes = File.ReadAllBytes(iconPath);
        PatchMain(inputMain, outputMain, iconBytes, testNoAdmin);
        PatchRuntime(inputRuntime, outputRuntime);
        Console.WriteLine("Patched main: " + outputMain);
        Console.WriteLine("Patched runtime: " + outputRuntime);
    }

    private static void PatchMain(string input, string output, byte[] iconBytes, bool testNoAdmin = false)
    {
        using ModuleDefMD mod = ModuleDefMD.Load(input, new ModuleCreationOptions { TryToLoadPdbFromDisk = false });
        TypeDef form = mod.Find("G_Mouse_Macro.a", false) ?? throw new Exception("form type not found");

        // ---- Metadata / identity ----
        mod.Name = NewName + ".dll";
        mod.Assembly!.Name = NewName;
        mod.Assembly.Version = new Version(1, 0, 0, 0);
        SetAssemblyString(mod, "System.Reflection.AssemblyCompanyAttribute", NewName);
        SetAssemblyString(mod, "System.Reflection.AssemblyCopyrightAttribute", "Copyright \u00a9 2026 " + NewName);
        SetAssemblyString(mod, "System.Reflection.AssemblyDescriptionAttribute", NewName + " precision macro");
        SetAssemblyString(mod, "System.Reflection.AssemblyFileVersionAttribute", NewVersion + ".0");
        SetAssemblyString(mod, "System.Reflection.AssemblyInformationalVersionAttribute", NewVersion);
        SetAssemblyString(mod, "System.Reflection.AssemblyProductAttribute", NewName);
        SetAssemblyString(mod, "System.Reflection.AssemblyTitleAttribute", NewName + " v" + NewVersion);

        // ---- Managed resources: logo + font resources get new names ----
        var newResources = new List<Resource>();
        bool logoReplaced = false;
        foreach (Resource res in mod.Resources)
        {
            if (res.Name.String.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                newResources.Add(new EmbeddedResource(NewName + ".logo.ico", iconBytes));
                logoReplaced = true;
            }
            else if (res.Name.String.StartsWith("G-Mouse_Macro.Assets.Fonts.", StringComparison.Ordinal))
            {
                var er = (EmbeddedResource)res;
                string suffix = res.Name.String["G-Mouse_Macro.Assets.Fonts.".Length..];
                newResources.Add(new EmbeddedResource(NewName + ".Assets.Fonts." + suffix, er.CreateReader().ToArray()));
            }
            else
            {
                newResources.Add(res);
            }
        }
        if (!logoReplaced) throw new Exception("logo resource not found");
        mod.Resources.Clear();
        foreach (Resource r in newResources) mod.Resources.Add(r);

        // ---- Recolor every Color.FromArgb(r,g,b) / (a,r,g,b) call ----
        int recolored = 0;
        foreach (TypeDef type in mod.GetTypes())
        {
            foreach (MethodDef method in type.Methods)
            {
                if (!method.HasBody) continue;
                IList<Instruction> ins = method.Body.Instructions;
                for (int i = 3; i < ins.Count; i++)
                {
                    if (ins[i].Operand is not IMethod called || called.Name != "FromArgb" || called.DeclaringType?.FullName != "System.Drawing.Color") continue;
                    int? r = GetInt32(ins[i - 3]);
                    int? g = GetInt32(ins[i - 2]);
                    int? b = GetInt32(ins[i - 1]);
                    if (r is null || g is null || b is null) continue;
                    if (ColorMap.TryGetValue((r.Value, g.Value, b.Value), out var mapped))
                    {
                        SetLdcI4(ins[i - 3], mapped.R);
                        SetLdcI4(ins[i - 2], mapped.G);
                        SetLdcI4(ins[i - 1], mapped.B);
                        recolored++;
                    }
                }
            }
        }
        Console.WriteLine("Recolored FromArgb calls: " + recolored);

        // ---- Startup in open source build: no license key, no HWID binding ----
        MethodDef ct = form.Methods.First(m => m.Name == "ct" && m.MethodSig.Params.Count == 1);
        FieldDef fGw = form.FindField("gW")!;
        FieldDef fGy = form.FindField("gy")!;
        FieldDef fHf = form.FindField("hf")!;
        FieldDef fHg = form.FindField("hg")!;
        FieldDef fHh = form.FindField("hh")!;
        FieldDef fEm = form.FindField("eM")!;
        FieldDef fHo = form.FindField("ho")!;

        var helperAsm = new AssemblyRefUser(new AssemblyNameInfo($"{HelperAssembly}, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"));
        var gateType = new TypeRefUser(mod, "OnyxAim.License", "Gate", helperAsm);
        var boot = new MemberRefUser(mod, "Boot", MethodSig.CreateStatic(mod.CorLibTypes.Void), gateType);
        var getPlan = new MemberRefUser(mod, "get_PlanLabel", MethodSig.CreateStatic(mod.CorLibTypes.String), gateType);
        var getStatus = new MemberRefUser(mod, "get_StatusText", MethodSig.CreateStatic(mod.CorLibTypes.String), gateType);
        var labelType = GetTypeRef(mod, "System.Windows.Forms", "Label");
        var setLabelText = new MemberRefUser(mod, "set_Text", MethodSig.CreateInstance(mod.CorLibTypes.Void, mod.CorLibTypes.String), labelType);

        var body = new CilBody { MaxStack = 8, InitLocals = false };
        body.Instructions.Add(OpCodes.Call.ToInstruction(boot));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Ldc_I4_1.ToInstruction());
        body.Instructions.Add(OpCodes.Stfld.ToInstruction(fGw));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Ldc_R8.ToInstruction(1.0));
        body.Instructions.Add(OpCodes.Stfld.ToInstruction(fGy));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Ldc_I4_M1.ToInstruction());
        body.Instructions.Add(OpCodes.Conv_I8.ToInstruction());
        body.Instructions.Add(OpCodes.Stfld.ToInstruction(fHf));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Ldc_I4_0.ToInstruction());
        body.Instructions.Add(OpCodes.Conv_I8.ToInstruction());
        body.Instructions.Add(OpCodes.Stfld.ToInstruction(fHg));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Ldc_I4_0.ToInstruction());
        body.Instructions.Add(OpCodes.Conv_I8.ToInstruction());
        body.Instructions.Add(OpCodes.Stfld.ToInstruction(fHh));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Call.ToInstruction(getPlan));
        body.Instructions.Add(OpCodes.Stfld.ToInstruction(fEm));
        body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
        body.Instructions.Add(OpCodes.Ldfld.ToInstruction(fHo));
        body.Instructions.Add(OpCodes.Call.ToInstruction(getStatus));
        body.Instructions.Add(OpCodes.Callvirt.ToInstruction(setLabelText));
        body.Instructions.Add(OpCodes.Ret.ToInstruction());
        ct.Body = body;
        ct.Body.MaxStack = 8;
        Console.WriteLine("Patched ct(bool) -> open source startup (no license gate)");

        // ---- Disable startup update check Y() ----
        MethodDef y = form.Methods.First(m => m.Name == "Y" && m.MethodSig.Params.Count == 0);
        var taskTypeRef = GetTypeRef(mod, "System.Threading.Tasks", "Task");
        var completedTask = new MemberRefUser(mod, "get_CompletedTask", MethodSig.CreateStatic(taskTypeRef.ToTypeSig()), taskTypeRef);
        var yBody = new CilBody { MaxStack = 2, InitLocals = false };
        yBody.Instructions.Add(OpCodes.Call.ToInstruction(completedTask));
        yBody.Instructions.Add(OpCodes.Ret.ToInstruction());
        y.Body = yBody;
        y.Body.MaxStack = 2;
        Console.WriteLine("Disabled startup update check Y()");

        // ---- OnyxAim control skin: redirect FlatButton / Dropdown / CardPanel painting ----
        PatchSkin(mod);

        if (testNoAdmin)
        {
            MethodDef bl = form.Methods.First(m => m.Name == "bl" && m.MethodSig.Params.Count == 0);
            var b = new CilBody { MaxStack = 1, InitLocals = false };
            b.Instructions.Add(OpCodes.Ldc_I4_1.ToInstruction());
            b.Instructions.Add(OpCodes.Ret.ToInstruction());
            bl.Body = b;
            Console.WriteLine("TEST BUILD: admin check bl() forced true");
        }

        mod.Write(output);
    }

    private static void PatchSkin(ModuleDefMD mod)
    {
        TypeDef form = mod.Find("G_Mouse_Macro.a", false) ?? throw new Exception("form type not found");
        var helperAsm = new AssemblyRefUser(new AssemblyNameInfo($"{HelperAssembly}, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"));
        var skinType = new TypeRefUser(mod, "OnyxAim.License", "Skin", helperAsm);
        TypeRef controlType = GetTypeRef(mod, "System.Windows.Forms", "Control");
        TypeRef paintArgsType = GetTypeRef(mod, "System.Windows.Forms", "PaintEventArgs");
        var sig = MethodSig.CreateStatic(mod.CorLibTypes.Void, controlType.ToTypeSig(), paintArgsType.ToTypeSig());

        foreach ((string typeName, string helperMethod) in new[]
                 {
                     ("FlatButton", "PaintButton"),
                     ("Dropdown", "PaintDropdown"),
                     ("CardPanel", "PaintCard"),
                 })
        {
            TypeDef nested = form.NestedTypes.FirstOrDefault(t => t.Name == typeName)
                ?? throw new Exception("skin target type not found: " + typeName);
            MethodDef onPaint = nested.Methods.FirstOrDefault(m => m.Name == "OnPaint" && m.MethodSig.Params.Count == 1)
                ?? throw new Exception("skin target OnPaint not found: " + typeName);
            var member = new MemberRefUser(mod, helperMethod, sig, skinType);
            var body = new CilBody { MaxStack = 2, InitLocals = false };
            body.Instructions.Add(OpCodes.Ldarg_0.ToInstruction());
            body.Instructions.Add(OpCodes.Ldarg_1.ToInstruction());
            body.Instructions.Add(OpCodes.Call.ToInstruction(member));
            body.Instructions.Add(OpCodes.Ret.ToInstruction());
            onPaint.Body = body;
            Console.WriteLine($"Skinned {typeName}.OnPaint -> Skin.{helperMethod}");
        }
    }

    private static TypeRef GetTypeRef(ModuleDefMD mod, string ns, string name)
    {
        string full = string.IsNullOrEmpty(ns) ? name : ns + "." + name;
        TypeRef? existing = mod.GetTypeRefs().FirstOrDefault(t => t.FullName == full);
        return existing ?? new TypeRefUser(mod, ns, name, mod.CorLibTypes.AssemblyRef);
    }

    private static void SetAssemblyString(ModuleDefMD mod, string attrType, string value)
    {
        foreach (CustomAttribute ca in mod.Assembly!.CustomAttributes)
        {
            if (ca.TypeFullName == attrType && ca.ConstructorArguments.Count == 1)
            {
                ca.ConstructorArguments[0] = new CAArgument(mod.CorLibTypes.String, value);
                return;
            }
        }
        Console.WriteLine("WARN: assembly attribute not found: " + attrType);
    }

    private static int? GetInt32(Instruction ins)
    {
        return ins.OpCode.Code switch
        {
            Code.Ldc_I4_M1 => -1,
            Code.Ldc_I4_0 => 0,
            Code.Ldc_I4_1 => 1,
            Code.Ldc_I4_2 => 2,
            Code.Ldc_I4_3 => 3,
            Code.Ldc_I4_4 => 4,
            Code.Ldc_I4_5 => 5,
            Code.Ldc_I4_6 => 6,
            Code.Ldc_I4_7 => 7,
            Code.Ldc_I4_8 => 8,
            Code.Ldc_I4_S => (sbyte)ins.Operand!,
            Code.Ldc_I4 => (int)ins.Operand!,
            _ => null
        };
    }

    private static void SetLdcI4(Instruction ins, int value)
    {
        ins.OpCode = OpCodes.Ldc_I4;
        ins.Operand = value;
    }

    // ---------------- Runtime string table ----------------

    private static void PatchRuntime(string input, string output)
    {
        using ModuleDefMD mod = ModuleDefMD.Load(input, new ModuleCreationOptions { TryToLoadPdbFromDisk = false });
        EmbeddedResource res = mod.Resources.OfType<EmbeddedResource>().First(r => r.Name == "strdata");
        byte[] data = res.CreateReader().ToArray();
        if (data.Length < 52) throw new Exception("strdata too short");
        int count = BitConverter.ToInt32(data, 0);
        byte[] key = data.AsSpan(4, 32).ToArray();
        byte[] iv = data.AsSpan(36, 16).ToArray();
        byte[] cipher = data.AsSpan(52).ToArray();
        byte[] plain;
        using (Aes aes = Aes.Create())
        {
            aes.Key = key; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
            plain = aes.CreateDecryptor().TransformFinalBlock(cipher, 0, cipher.Length);
        }
        var strings = new List<string>(count);
        int offset = 0;
        for (int i = 0; i < count; i++)
        {
            int len = BitConverter.ToInt32(plain, offset); offset += 4;
            strings.Add(Encoding.UTF8.GetString(plain, offset, len)); offset += len;
        }
        if (offset != plain.Length) throw new Exception($"strdata parse mismatch: {offset} != {plain.Length}");

        int changed = 0;
        var overrides = new Dictionary<int, string>
        {
            [59] = "onyxaim.json",
            [141] = "Status Aplikasi  : sessOk=",
            [171] = "Open Source",
            [172] = "Gratis & Open Source \u2022 Tanpa Key",
            [173] = "Versi",
            [174] = "Salin",
            [175] = "OnyxAim gratis dan open source. Tanpa key dan tanpa ikatan perangkat.",
            [180] = "OnyxAim v",
            [181] = "Macro presisi untuk game. Gratis dan open source.",
            [366] = "Precision Macro",
            [393] = "device_id",
            [398] = "device-id.txt",
            [424] = "UNKNOWN_DEVICE",
            [440] = NewVersion,
            [444] = "OnyxAim " + NewVersion,
            [485] = "DeviceId",
            [496] = "https://github.com/mizureyna21/OnyxAim",
            [497] = "OnyxAim",
            [498] = "OnyxAim gratis dan open source. Tidak ada ikatan perangkat.\n\nInfo: ",
            [499] = "",
            [500] = "OK",
            [506] = "Data yang akan dikirim (ID diagnostik saja):",
            [507] = "ID diagnostik: ",
            [651] = "Masalah aplikasi",
            [1063] = "Info & Open Source",
            [1064] = "Info & Open Source",
            [1067] = "Bantuan dan tentang aplikasi.",
            [1068] = "Help and about the app.",
            [1616] = "Info",
            [1617] = "Info",
            [1618] = "Info",
            [1619] = "info.versi",
            [1620] = "Versi",
            [1621] = "Versi",
            [1623] = "Salin",
            [1624] = "Salin",
            [1625] = "Tersalin.",
            [1626] = "Tersalin ke clipboard.",
            [1627] = "Copied to clipboard.",
            [1628] = "Copiado para a area de transferencia.",
            [1629] = "info.versi.d",
            [1630] = "OnyxAim gratis dan open source. Tidak ada ikatan perangkat.",
            [1631] = "OnyxAim is free and open source. No device binding.",
            [1632] = "OnyxAim e gratuito e open source. Nao ha vinculacao de dispositivo.",
            [1662] = "Masalah aplikasi",
            [1663] = "Problema do aplicativo",
            [1676] = "Ikut terkirim: versi aplikasi, info OS, nama proses yang berjalan, dan ringkasan setelan macro.",
            [1677] = "Sent along: app version, OS info, running process names and a summary of macro settings.",
            [1678] = "Enviado junto: versao do app, informacoes do SO, nomes dos processos em execucao e resumo das configuracoes do macro.",
            [1766] = "Memuat OnyxAim...",
            [1768] = "Status: Open Source",
            [1769] = "OnyxAim gratis dan open source. Semua fitur terbuka tanpa key.",
            [1770] = "OnyxAim",
            [1771] = "OnyxAim gratis dan open source. Semua fitur terbuka tanpa key.",
            [1772] = "OnyxAim",
            [1774] = "Status: Gratis & Open Source",
            [1776] = "Status: Gratis & Open Source",
            [1784] = "OnyxAim gratis dan open source.\n\n",
            [1785] = "\nSemua fitur sudah terbuka tanpa key.",
            [1786] = "https://github.com/mizureyna21/OnyxAim",
            [1807] = "https://github.com/mizureyna21/OnyxAim/issues/new",
            [1837] = "OnyxAim single-instance watcher",
            [1840] = "device_id = ",
            [1873] = "OnyxAim Input Hook",
        };
        for (int i = 0; i < strings.Count; i++)
        {
            string before = strings[i];
            string s = before;
            s = s.Replace("G-Mouse Macro", NewName, StringComparison.Ordinal);
            s = s.Replace("G-Macro", NewName, StringComparison.Ordinal);
            s = s.Replace("GMacro", NewName, StringComparison.Ordinal);
            s = s.Replace("garzk.net", "onyxaim.invalid", StringComparison.OrdinalIgnoreCase);
            if (overrides.TryGetValue(i, out string? replacement)) s = replacement;
            if (s != before)
            {
                strings[i] = s;
                changed++;
            }
        }
        Console.WriteLine($"Strings changed: {changed} / {strings.Count}");

        // Rebuild plaintext with little-endian count + length-prefixed UTF-8 entries.
        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            foreach (string s in strings)
            {
                byte[] b = Encoding.UTF8.GetBytes(s);
                bw.Write(b.Length);
                bw.Write(b);
            }
        }
        byte[] newPlain = ms.ToArray();

        byte[] newKey = RandomNumberGenerator.GetBytes(32);
        byte[] newIv = RandomNumberGenerator.GetBytes(16);
        byte[] newCipher;
        using (Aes aes = Aes.Create())
        {
            aes.Key = newKey; aes.IV = newIv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
            newCipher = aes.CreateEncryptor().TransformFinalBlock(newPlain, 0, newPlain.Length);
        }
        byte[] newData = new byte[52 + newCipher.Length];
        BitConverter.GetBytes(count).CopyTo(newData, 0);
        newKey.CopyTo(newData, 4);
        newIv.CopyTo(newData, 36);
        newCipher.CopyTo(newData, 52);

        mod.Resources.Remove(res);
        mod.Resources.Add(new EmbeddedResource("strdata", newData));
        mod.Write(output);
    }
}



