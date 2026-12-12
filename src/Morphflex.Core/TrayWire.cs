using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Morphflex.Core;

public sealed record TrayResponse(int Version, bool Ok,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Result = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error = null);

public static class TrayWire
{
    public const int Version = 1;
    public const int RequestLimit = 16 * 1024;
    public const int ResponseLimit = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 16,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static async Task<T> ReadAsync<T>(Stream stream, int limit, CancellationToken cancellation = default)
    {
        var prefix = new byte[4];
        await stream.ReadExactlyAsync(prefix, cancellation).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(prefix);
        if (length == 0 || length > limit) throw new InvalidDataException("Invalid frame size.");
        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancellation).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(payload, Options) ?? throw new InvalidDataException("Empty frame.");
    }

    public static async Task WriteAsync<T>(Stream stream, T value, int limit, CancellationToken cancellation = default)
    {
        using var payload = new FrameBuffer(limit);
        JsonSerializer.Serialize(payload, value, Options);
        var prefix = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(prefix, (uint)payload.Length);
        await stream.WriteAsync(prefix, cancellation).ConfigureAwait(false);
        await stream.WriteAsync(payload.GetBuffer().AsMemory(0, (int)payload.Length), cancellation).ConfigureAwait(false);
        await stream.FlushAsync(cancellation).ConfigureAwait(false);
    }

    private sealed class FrameBuffer(int limit) : MemoryStream
    {
        private void Check(int count)
        {
            if (Position + count > limit) throw new InvalidDataException("Frame exceeds the limit.");
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Check(buffer.Length);
            base.Write(buffer);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Check(count);
            base.Write(buffer, offset, count);
        }
    }
}
