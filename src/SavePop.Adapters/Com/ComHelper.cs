using System.Reflection;
using System.Runtime.InteropServices;

namespace SavePop.Adapters.Com;

public static class ComHelper
{
    public const int RPC_E_CALL_REJECTED = unchecked((int)0x80010001);
    public const int RPC_E_SERVERCALL_RETRYLATER = unchecked((int)0x8001010A);
    public const int VBA_E_IGNORE = unchecked((int)0x800AC472);

    public static bool IsComBusy(Exception ex)
    {
        if (ex is TargetInvocationException tie && tie.InnerException is not null)
        {
            return IsComBusy(tie.InnerException);
        }

        if (ex is COMException comEx)
        {
            return comEx.HResult is RPC_E_CALL_REJECTED or RPC_E_SERVERCALL_RETRYLATER or VBA_E_IGNORE;
        }

        return false;
    }

    public static object? GetProperty(object comObj, string propertyName)
    {
        return comObj.GetType().InvokeMember(
            propertyName,
            BindingFlags.GetProperty,
            binder: null,
            target: comObj,
            args: null);
    }

    public static string GetStringProperty(object comObj, string propertyName)
    {
        object? value = GetProperty(comObj, propertyName);
        return value?.ToString() ?? string.Empty;
    }

    public static bool GetBoolProperty(object comObj, string propertyName)
    {
        object? value = GetProperty(comObj, propertyName);
        return value switch
        {
            bool b => b,
            int i => i != 0,
            short s => s != 0,
            long l => l != 0,
            _ => value is not null && Convert.ToInt32(value) != 0
        };
    }

    public static int GetInt32Property(object comObj, string propertyName, int defaultValue = 0)
    {
        object? value = GetProperty(comObj, propertyName);
        if (value is null)
        {
            return defaultValue;
        }

        return Convert.ToInt32(value);
    }

    public static string GetComObjectIdentity(object comObj)
    {
        nint unk = Marshal.GetIUnknownForObject(comObj);
        try
        {
            return $"com:0x{unk:X}";
        }
        finally
        {
            Marshal.Release(unk);
        }
    }

    public static void SafeReleaseComObject(object? obj)
    {
        if (obj is null)
        {
            return;
        }

        try
        {
            if (Marshal.IsComObject(obj))
            {
                Marshal.ReleaseComObject(obj);
            }
        }
        catch
        {
            // Ignore release errors during cleanup
        }
    }
}
