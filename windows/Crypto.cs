using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace QuickBeam;

public static class Crypto
{
    public static byte[] RandomBytes(int count)
    {
        var buf = new byte[count];
        RandomNumberGenerator.Fill(buf);
        return buf;
    }

    public static string GeneratePin()
    {
        var value = RandomNumberGenerator.GetInt32(0, 1_000_000);
        return value.ToString("D6");
    }

    public static byte[] DerivePinKey(string pin, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(pin.Trim()),
            salt,
            Protocol.Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            Protocol.KeySize);
    }

    public static byte[] ComputePairTag(byte[] pinKey, string senderId, string receiverNonce)
    {
        var data = Encoding.UTF8.GetBytes($"{senderId}:{receiverNonce}");
        return HMACSHA256.HashData(pinKey, data);
    }

    public static bool FixedTimeEquals(byte[] a, byte[] b)
    {
        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    /// <summary>
    /// Returns ciphertext || 16-byte GCM tag.
    /// </summary>
    public static byte[] EncryptBytes(byte[] key, byte[] nonce, byte[] plaintext, byte[] aad)
    {
        var output = new byte[plaintext.Length + Protocol.TagSize];
        using var aes = new AesGcm(key, Protocol.TagSize);
        aes.Encrypt(nonce, plaintext, output.AsSpan(0, plaintext.Length), output.AsSpan(plaintext.Length, Protocol.TagSize), aad);
        return output;
    }

    /// <summary>
    /// Expects ciphertext || 16-byte GCM tag.
    /// </summary>
    public static byte[] DecryptBytes(byte[] key, byte[] nonce, byte[] ciphertextWithTag, byte[] aad)
    {
        if (ciphertextWithTag.Length < Protocol.TagSize)
            throw new CryptographicException("Ciphertext too short.");
        int plainLen = ciphertextWithTag.Length - Protocol.TagSize;
        var plaintext = new byte[plainLen];
        using var aes = new AesGcm(key, Protocol.TagSize);
        aes.Decrypt(nonce, ciphertextWithTag.AsSpan(0, plainLen), ciphertextWithTag.AsSpan(plainLen, Protocol.TagSize), plaintext, aad);
        return plaintext;
    }

    public static void DeriveChunkNonce(byte[] baseNonce, uint chunkIndex, Span<byte> destination)
    {
        baseNonce.CopyTo(destination);
        var idxBytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(idxBytes, chunkIndex);
        for (int i = 0; i < 4; i++)
        {
            destination[Protocol.NonceSize - 4 + i] ^= idxBytes[i];
        }
    }

    public static byte[] EncryptChunkFrame(byte[] key, byte[] baseNonce, string senderId, uint chunkIndex, ReadOnlySpan<byte> plaintext)
    {
        Span<byte> nonce = stackalloc byte[Protocol.NonceSize];
        DeriveChunkNonce(baseNonce, chunkIndex, nonce);
        var aad = Encoding.UTF8.GetBytes($"{senderId}:{chunkIndex}");

        var frame = new byte[4 + plaintext.Length + Protocol.TagSize];
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(0, 4), (uint)plaintext.Length);

        using var aes = new AesGcm(key, Protocol.TagSize);
        aes.Encrypt(
            nonce,
            plaintext,
            frame.AsSpan(4, plaintext.Length),
            frame.AsSpan(4 + plaintext.Length, Protocol.TagSize),
            aad);
        return frame;
    }

    public static async Task EncryptStreamAsync(
        Stream input,
        Stream output,
        byte[] key,
        byte[] baseNonce,
        string senderId,
        Action<long>? onProgress,
        CancellationToken ct)
    {
        var readBuf = new byte[Protocol.ChunkSize];
        var lenBuf = new byte[4];
        uint chunkIndex = 0;
        long sent = 0;

        while (true)
        {
            int read = await ReadUpToAsync(input, readBuf, ct);
            if (read == 0)
                break;

            var frame = EncryptChunkFrame(key, baseNonce, senderId, chunkIndex, readBuf.AsSpan(0, read));
            await output.WriteAsync(frame, ct);
            sent += read;
            chunkIndex++;
            onProgress?.Invoke(sent);
        }

        // End-of-stream sentinel (length 0)
        BinaryPrimitives.WriteUInt32BigEndian(lenBuf, 0);
        await output.WriteAsync(lenBuf, ct);
        await output.FlushAsync(ct);
    }

    public static async Task<long> DecryptStreamAsync(
        Stream input,
        Stream output,
        byte[] key,
        byte[] baseNonce,
        string senderId,
        Action<long>? onProgress,
        CancellationToken ct)
    {
        var lenBuf = new byte[4];
        var cipherBuf = new byte[Protocol.ChunkSize + Protocol.TagSize];
        var plainBuf = new byte[Protocol.ChunkSize];
        var nonce = new byte[Protocol.NonceSize];
        uint chunkIndex = 0;
        long received = 0;

        using var aes = new AesGcm(key, Protocol.TagSize);

        while (true)
        {
            int got = await ReadExactOrEofAsync(input, lenBuf, ct);
            if (got == 0)
                break;
            if (got < 4)
                throw new EndOfStreamException("Truncated chunk header.");

            uint plainLen = BinaryPrimitives.ReadUInt32BigEndian(lenBuf);
            if (plainLen == 0)
                break;
            if (plainLen > Protocol.ChunkSize)
                throw new CryptographicException($"Invalid chunk length: {plainLen}");

            int need = (int)plainLen + Protocol.TagSize;
            await ReadExactAsync(input, cipherBuf.AsMemory(0, need), ct);

            DeriveChunkNonce(baseNonce, chunkIndex, nonce);
            var aad = Encoding.UTF8.GetBytes($"{senderId}:{chunkIndex}");

            aes.Decrypt(
                nonce,
                cipherBuf.AsSpan(0, (int)plainLen),
                cipherBuf.AsSpan((int)plainLen, Protocol.TagSize),
                plainBuf.AsSpan(0, (int)plainLen),
                aad);

            await output.WriteAsync(plainBuf.AsMemory(0, (int)plainLen), ct);
            received += plainLen;
            chunkIndex++;
            onProgress?.Invoke(received);
        }

        await output.FlushAsync(ct);
        return received;
    }

    private static async Task<int> ReadUpToAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct);
            if (n == 0) break;
            total += n;
        }
        return total;
    }

    private static async Task<int> ReadExactOrEofAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct);
            if (n == 0) return total;
            total += n;
        }
        return total;
    }

    private static async Task ReadExactAsync(Stream stream, Memory<byte> buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.Slice(total), ct);
            if (n == 0) throw new EndOfStreamException("Unexpected end of encrypted stream.");
            total += n;
        }
    }
}
