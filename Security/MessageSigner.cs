// [Your Name Here]
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 2: Security & Encryption
// Due: Week 10 | Work on: Weeks 6-9
//

using System.Security.Cryptography;
using SecureMessenger.Core;

namespace SecureMessenger.Security;

/// <summary>
/// Sprint 2: Message signing and verification.
/// Uses RSA with SHA-256 for digital signatures.
///
/// Digital Signature Configuration:
/// - Algorithm: RSA with SHA-256
/// - Padding: PKCS#1 v1.5 (RSASignaturePadding.Pkcs1)
///
/// Purpose:
/// - Signing proves the message came from the claimed sender
/// - Verification detects if the message was tampered with
/// - Reject any message with an invalid signature
/// </summary>
public class MessageSigner
{
    private readonly RSA _rsa;

    /// <summary>
    /// Create a MessageSigner with an RSA key pair.
    /// Use your own RSA instance for signing outgoing messages.
    /// </summary>
    public MessageSigner(RSA rsa)
    {
        _rsa = rsa;
    }

    /// <summary>
    /// Sign data with our private key.
    ///
    /// 1. Use _rsa.SignData() with:
    ///    - The data bytes to sign
    ///    - HashAlgorithmName.SHA256
    ///    - RSASignaturePadding.Pkcs1
    /// 2. Return the signature bytes
    /// </summary>
    public byte[] SignData(byte[] data)
    {
        return this._rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    /// <summary>
    /// Verify a message signature with the sender's public key.
    ///
    /// 1. Create a new RSA instance for the sender's public key
    /// 2. Import the sender's public key
    /// 3. Use VerifyData() with:
    ///    - The original data bytes
    ///    - The signature bytes
    ///    - HashAlgorithmName.SHA256
    ///    - RSASignaturePadding.Pkcs1
    /// 4. If verification fails:
    ///    - Print a warning: "WARNING: Invalid signature detected - message may be tampered!"
    /// 5. Handle CryptographicException:
    ///    - Print error: "ERROR: Failed to verify signature - rejecting message"
    ///    - Return false
    /// 6. Return the verification result (true if valid, false if invalid)
    ///
    /// Security Note: Always reject messages with invalid signatures!
    /// </summary>
    public bool VerifyData(byte[] data, byte[] signature, byte[] publicKey)
    {
        using RSA rsa = RSA.Create();
        try
        {
            rsa.ImportRSAPublicKey(publicKey, out _);
            bool valid = rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            if (!valid)
            {
                Console.WriteLine("WARNING: Invalid signature detected - message may be tampered!");
            }
            return valid;
        } catch (CryptographicException)
        {
            Console.WriteLine("ERROR: Failed to verify signature - rejecting message");
            return false;
        }
    }

    /// <summary>
    /// Sign a message with our private key.
    ///
    /// This signs the encrypted content in the message and stores it in the
    /// Signature field, then stores the public key in the PublicKey field.
    /// </summary>
    public void SignMessage(Message message)
    {
        message.Signature = this.SignData(message.EncryptedContent ?? []);
        message.PublicKey = this._rsa.ExportRSAPublicKey();
    }

    /// <summary>
    /// Verify a message using its provided public key.
    ///
    /// This verifies that the encrypted content matches the signature from the
    /// message's provided public key. If it doesn't match, this function logs
    /// an error and returns false.
    /// </summary>
    public bool VerifyMessage(Message message)
    {
        return
            message.Signature is not null &&
            message.PublicKey is not null &&
            this.VerifyData(message.EncryptedContent ?? [], message.Signature, message.PublicKey);
    }
}
