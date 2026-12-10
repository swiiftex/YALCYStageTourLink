using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;

namespace YALCYStageTour;

/// <summary>
/// Copies the game's timed name lists (ManagedList&lt;(Microseconds, string[])&gt;) out of game memory.
/// It reads the list's fields directly instead of through the generated generic wrappers, which do not
/// handle value tuples of game types well. Read-only: nothing in the game is changed.
/// </summary>
internal static unsafe class ChartReader
{
    private const int ElementSize = 16; // long microseconds + string[] reference
    private static readonly int ArrayData = IntPtr.Size * 4; // Il2CppArray: object header, bounds, max_length

    /// <summary>Reads the list held in the named field of an object, such as VenueTrack's lighting events.</summary>
    public static List<ChartEvent> ReadField(IntPtr owner, string fieldName)
    {
        var result = new List<ChartEvent>();
        if (owner == IntPtr.Zero) return result;
        var list = ReadPointer(owner, fieldName);
        if (list == IntPtr.Zero) return result;

        var buffer = ReadPointer(list, "_buffer");
        var count = ReadInt(list, "<Count>k__BackingField");
        if (buffer == IntPtr.Zero || count <= 0) return result;

        var elementSize = IL2CPP.il2cpp_array_element_size(IL2CPP.il2cpp_object_get_class(buffer));
        if (elementSize != ElementSize)
        {
            throw new InvalidOperationException($"{fieldName} entries are {elementSize} bytes, expected {ElementSize}; the game has changed");
        }

        var length = (int)IL2CPP.il2cpp_array_length(buffer);
        var data = (byte*)buffer + ArrayData;
        for (var i = 0; i < Math.Min(count, length); i++)
        {
            var entry = data + (i * ElementSize);
            result.Add(new ChartEvent(*(long*)entry, ReadStrings(*(IntPtr*)(entry + 8))));
        }

        return result;
    }

    private static string[] ReadStrings(IntPtr array)
    {
        if (array == IntPtr.Zero) return Array.Empty<string>();
        var length = (int)IL2CPP.il2cpp_array_length(array);
        var names = new string[length];
        var data = (IntPtr*)((byte*)array + ArrayData);
        for (var i = 0; i < length; i++)
        {
            names[i] = data[i] == IntPtr.Zero ? string.Empty : IL2CPP.Il2CppStringToManaged(data[i]) ?? string.Empty;
        }

        return names;
    }

    private static IntPtr ReadPointer(IntPtr obj, string field) => *(IntPtr*)((byte*)obj + Offset(obj, field));

    private static int ReadInt(IntPtr obj, string field) => *(int*)((byte*)obj + Offset(obj, field));

    private static int Offset(IntPtr obj, string field)
    {
        var klass = IL2CPP.il2cpp_object_get_class(obj);
        var info = IL2CPP.il2cpp_class_get_field_from_name(klass, field);
        if (info == IntPtr.Zero)
        {
            throw new InvalidOperationException($"{IL2CPP.il2cpp_class_get_name_(klass)} has no field {field}; the game has changed");
        }

        return (int)IL2CPP.il2cpp_field_get_offset(info);
    }
}
