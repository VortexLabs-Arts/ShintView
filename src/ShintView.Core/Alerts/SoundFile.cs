using System.Buffers.Binary;

namespace ShintView.Core.Alerts;

public static class SoundFile
{
    private const int HeaderSize = 44;

    public static byte[] AtVolume(byte[] wave, double percent)
    {
        var louder = Math.Clamp(percent, 0, 100) / 100;
        var result = wave.ToArray();
        for (var index = HeaderSize; index + 1 < result.Length; index += 2)
        {
            var sample = BinaryPrimitives.ReadInt16LittleEndian(result.AsSpan(index));
            BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan(index), (short)(sample * louder));
        }

        return result;
    }
}
