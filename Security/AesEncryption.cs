// Matthew Cornell
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 2: Security & Encryption
// Due: Week 10 | Work on: Weeks 6-9
//

using System.Security.Cryptography;
using System.Text;

namespace SecureMessenger.Security;

/// <summary>
/// Sprint 2: AES encryption for message content.
/// Uses AES-256-CBC with random IV for each message.
///
/// AES-256 Configuration:
/// - Key size: 256 bits (32 bytes)
/// - Block size: 128 bits (16 bytes)
/// - Mode: CBC (Cipher Block Chaining)
/// - IV: Random 16 bytes, prepended to ciphertext
///
/// Wire format: [IV (16 bytes)][Ciphertext (variable length)]
/// </summary>
public class AesEncryption
{
    private readonly byte[] _key;

    /// <summary>
    /// Create with existing key (32 bytes for AES-256)
    /// </summary>
    public AesEncryption(byte[] key)
    {
        if (key.Length != 32)
            throw new ArgumentException("AES-256 requires a 32-byte key", nameof(key));
        _key = key;
    }

    /// <summary>
    /// Generate a new random AES-256 key.
    ///
    /// TODO:test
    /// 1. Create an Aes instance using Aes.Create()
    /// 2. Set KeySize to 256
    /// 3. Call GenerateKey() to create a random key
    /// 4. Return the generated key bytes
    ///
    /// Hint: Use a 'using' statement for proper disposal
    /// </summary>
    public static byte[] GenerateKey()
    {
        using Aes aes = Aes.Create();
        aes.KeySize = 256;
        aes.GenerateKey();
        return aes.Key;
    }

    /// <summary>
    /// Encrypt plaintext message using AES-256-CBC.
    ///
    /// TODO: test
    /// 1. Create an Aes instance and configure:
    ///    - Set Key to _key
    ///    - Set Mode to CipherMode.CBC
    ///    - Generate a random IV using GenerateIV()
    /// 2. Create an encryptor using CreateEncryptor()
    /// 3. Convert plaintext to bytes using UTF8 encoding
    /// 4. Encrypt using TransformFinalBlock()
    /// 5. Create result array: [IV][Ciphertext]
    ///    - Use Buffer.BlockCopy to combine IV and ciphertext
    /// 6. Return the combined result
    ///
    /// Important: The IV must be prepended to the ciphertext so the
    /// receiver can extract it for decryption.
    /// </summary>
    public byte[] Encrypt(string plaintext)
    {
        using Aes aes = Aes.Create();
        aes.Key = _key;
        aes.Mode = CipherMode.CBC;
        aes.GenerateIV();
        int textLength = Encoding.UTF8.GetByteCount(plaintext);
        int bytesLength = (textLength + 15) & ~0xf;
        byte[] utf8 = new byte[bytesLength]; // round up to the next multiple of 16
        Encoding.UTF8.GetBytes(plaintext, 0, plaintext.Length, utf8, 0);
        for (int i = textLength; i < bytesLength; ++i) utf8[i] = 0xff; // not a valid byte in UTF-8
        int cipherLen = aes.GetCiphertextLengthCbc(bytesLength, PaddingMode.None);
        byte[] output = new byte[16 + cipherLen];
        Buffer.BlockCopy(aes.IV, 0, output, 0, 16);
        aes.EncryptCbc(utf8, aes.IV, new Span<byte>(output, 16, cipherLen), PaddingMode.None);
        return output;
    }

    /// <summary>
    /// Decrypt ciphertext back to plaintext.
    ///
    /// TODO: test
    /// 1. Create an Aes instance and configure:
    ///    - Set Key to _key
    ///    - Set Mode to CipherMode.CBC
    /// 2. Extract the IV from the first 16 bytes of ciphertext
    ///    - Create a 16-byte array for IV
    ///    - Use Buffer.BlockCopy to extract it
    ///    - Set aes.IV to the extracted IV
    /// 3. Extract the actual ciphertext (everything after IV)
    ///    - Create array of size (ciphertext.Length - 16)
    ///    - Use Buffer.BlockCopy to extract it
    /// 4. Create a decryptor using CreateDecryptor()
    /// 5. Decrypt using TransformFinalBlock()
    /// 6. Convert decrypted bytes to string using UTF8 encoding
    /// 7. Return the plaintext string
    /// </summary>
    public string Decrypt(byte[] ciphertext)
    {
        byte[] ivBuf = new byte[16];
        Buffer.BlockCopy(ciphertext, 0, ivBuf, 0, 16);
        using Aes aes = Aes.Create();
        aes.Key = _key;
        aes.Mode = CipherMode.CBC;
        aes.IV = ivBuf;
        byte[] utf8 = aes.DecryptCbc(new ReadOnlySpan<byte>(ciphertext, 16, ciphertext.Length - 16), ivBuf, PaddingMode.None);
        // strip trailing padding
        int bytesLength = utf8.Length;
        while (bytesLength > 0 && utf8[bytesLength - 1] == 0xff)
            --bytesLength;
        return Encoding.UTF8.GetString(new ReadOnlySpan<byte>(utf8, 0, bytesLength));
    }
}
