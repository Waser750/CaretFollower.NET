# Windows PowerShell 5.1 provides the .NET Framework type library converter.
$ErrorActionPreference = 'Stop'
[Environment]::CurrentDirectory = $PWD.Path
Add-Type -TypeDefinition @'
using System;
using System.Reflection;
using System.Runtime.InteropServices;

public sealed class WindowsUia : ITypeLibImporterNotifySink
{
    [DllImport("oleaut32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void LoadTypeLibEx(string path, int registration,
        [MarshalAs(UnmanagedType.Interface)] out object library);

    public Assembly ResolveRef(object typeLib) { throw new NotSupportedException(); }
    public void ReportEvent(ImporterEventKind kind, int code, string description) { }

    public static void Generate(string systemDll)
    {
        object library;
        LoadTypeLibEx(systemDll, 2, out library); // REGKIND_NONE
        const string file = "CaretInterop.dll";
        var interop = new TypeLibConverter().ConvertTypeLibToAssembly(
            library, file, TypeLibImporterFlags.None, new WindowsUia(), null, null, "UIA", null);
        interop.Save(file);
    }
}
'@
[WindowsUia]::Generate((Join-Path ([Environment]::SystemDirectory) 'UIAutomationCore.dll'))
