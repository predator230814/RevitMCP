namespace BimIt.Revit.Addin.Tests;

internal static class GeneratedWriteLoopFixtures
{
    public static byte[] AboveFiveMillion()
    {
        var resource = typeof(GeneratedWriteLoopFixtures).Assembly.GetManifestResourceNames()
            .Single(item => item.EndsWith("loop-2000000.dll", StringComparison.Ordinal));
        using var stream = typeof(GeneratedWriteLoopFixtures).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(resource);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        var marker = new byte[] { 0x20, 0x80, 0x84, 0x1E, 0x00 };
        var first = IndexOf(bytes, marker, 0);
        if (first < 0 || IndexOf(bytes, marker, first + 1) >= 0)
        {
            throw new InvalidOperationException("The 2000000 loop constant was not unique.");
        }

        // ldc.i4 5000001. The cooperative budget stops at 5000001 charges.
        bytes[first + 1] = 0x41;
        bytes[first + 2] = 0x4B;
        bytes[first + 3] = 0x4C;
        bytes[first + 4] = 0x00;
        return bytes;
    }

    private static int IndexOf(byte[] bytes, byte[] marker, int start)
    {
        for (var index = start; index <= bytes.Length - marker.Length; index++)
        {
            var matched = true;
            for (var offset = 0; offset < marker.Length; offset++)
            {
                if (bytes[index + offset] != marker[offset])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                return index;
            }
        }

        return -1;
    }
}
