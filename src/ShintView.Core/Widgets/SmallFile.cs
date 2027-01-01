namespace ShintView.Core.Widgets;

public static class SmallFile
{
    public static async Task<byte[]?> ReadAsync(Stream file, int limit)
    {
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        for (var read = await file.ReadAsync(buffer); read > 0; read = await file.ReadAsync(buffer))
        {
            if (copy.Length + read > limit)
            {
                return null;
            }

            copy.Write(buffer, 0, read);
        }

        return copy.ToArray();
    }
}
