using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.Marshalling;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32.SafeHandles;
using NSec.Cryptography;
using Serilog;
using PublicKey = NSec.Cryptography.PublicKey;


namespace Jammer.Core;

public class Crypto
{
    private static ILogger _cryptoLogger = Log.ForContext("SourceContext", "ECDH");
    public static class AES
    {
        private const int nonceSize= 12;
        private const int tagSize = 16;
        
        
        public static byte[] Encrypt(string data, byte[] key)
        {
            byte[] dataBytes = Encoding.UTF8.GetBytes(data);
            byte[] finalPackage = new byte[nonceSize+dataBytes.Length+tagSize];
            
            RandomNumberGenerator.Fill(finalPackage.AsSpan(0, nonceSize));
            
            using (AesGcm _aesGcm = new AesGcm(key,tagSizeInBytes:16))
            {
                _aesGcm.Encrypt(finalPackage.AsSpan(0, nonceSize),
                    dataBytes,
                    finalPackage.AsSpan(nonceSize, dataBytes.Length),
                    finalPackage.AsSpan(nonceSize + dataBytes.Length, tagSize));
            }
            
            return finalPackage;
        }
        
        public static byte[] Encrypt(byte[] data, byte[] key)
        {
            if (data==null)
            {
                throw new NullReferenceException("[Crypto] массив байт data пустой");
            }
            
            byte[] finalPackage = new byte[nonceSize + data.Length + tagSize];
            
            RandomNumberGenerator.Fill(finalPackage.AsSpan(0, nonceSize));
            
            using (AesGcm _aesGcm = new AesGcm(key,tagSizeInBytes:16))
            {
                _aesGcm.Encrypt(finalPackage.AsSpan(0, nonceSize),
                    data,
                    finalPackage.AsSpan(nonceSize, data.Length),
                    finalPackage.AsSpan(nonceSize+data.Length, tagSize));
            }
            
            return finalPackage;
        }

        public static byte[] Decrypt(byte[] encryptedData, byte[] key)
        {
            if (encryptedData == null)
            {
                throw new ArgumentNullException(nameof(encryptedData),
                    "[Crypto] пакет не имеет ссылки на объект в куче");
            }
            if (encryptedData.Length<(nonceSize + tagSize))
            {
                throw new ArgumentException(
                    "[Crypto] пакет слишком короткий: отсутствует место для nonce и тега", 
                    nameof(encryptedData));
            }
            
            int encryptedDataLenght = encryptedData.Length - nonceSize - tagSize;

            ReadOnlySpan<byte> nonce = encryptedData.AsSpan(0, nonceSize);
            ReadOnlySpan<byte> cipherText = encryptedData.AsSpan(nonceSize, encryptedDataLenght);
            ReadOnlySpan<byte> tag = encryptedData.AsSpan(nonceSize + encryptedDataLenght, tagSize);
            
            byte[] decryptedData = new byte[encryptedDataLenght];
            
            using (AesGcm _aesGcm = new AesGcm(key, tagSizeInBytes:16))
            {
                _aesGcm.Decrypt(nonce, cipherText, tag, decryptedData);
            }
            
            return decryptedData;
        }
        
        
    }

    public class ECDH
    {
        private readonly KeyAgreementAlgorithm _algorithm = KeyAgreementAlgorithm.X25519;
        
        private Key _privateKey;
    
        private PublicKey _publicKey;

        private void KeyGeneration()
        {
            KeyCreationParameters keyCreationParameters = new KeyCreationParameters
                { ExportPolicy = KeyExportPolicies.AllowPlaintextExport };
            
            _privateKey = Key.Create(_algorithm, keyCreationParameters);
            _publicKey = _privateKey.PublicKey;
        }
        
        //PublicKey --> bytes
        private byte[] GetPublicKeyBytes()
        {
            if (_publicKey == null)
            {
                throw new InvalidOperationException("Критическая ошибка: публичный ключ отсутствует или не сгенерирован");
            }
            
            byte[] publicKeyBytes = _publicKey.Export(KeyBlobFormat.RawPublicKey);
            
            return publicKeyBytes; 
        }
        
        
        //bytes --> PublicKey
        private PublicKey ImportPublicKey(byte[] publicKeyBytes)
        {
            if (publicKeyBytes == null || publicKeyBytes.Length!=32)
            {
                int actualLength = publicKeyBytes?.Length ?? 0;
                throw new ArgumentNullException($"Критическая ошибка: публичный ключ отсутствует или неверной длины {actualLength}");
            }
            
            try
            {
                return PublicKey.Import(_algorithm, publicKeyBytes, KeyBlobFormat.RawPublicKey);
            }
            catch (Exception ex)
            {
                
                throw new InvalidOperationException("Критическая ошибка: не удалось импортировать ключ", ex);
            }
        }

        

        private byte[] CreateSecret(PublicKey publicKey)
        {
            if (_privateKey==null || publicKey==null)
            {
                throw new ArgumentNullException(
                    "Критическая ошибка: не удалось создать общий секрет, приватный или публичный ключи отсутствуют");
            }

            using (SharedSecret secret = _algorithm.Agree(_privateKey, publicKey))
            {
                //fix: сделать случайную соль и обмен ею
                byte[] salt = Array.Empty<byte>();
                byte[] info = Encoding.UTF8.GetBytes("jammer-session-key");
                
                byte[] aesKeyBytes = KeyDerivationAlgorithm.HkdfSha256.DeriveBytes(secret, salt, info, 32);
        
                return aesKeyBytes;
            }
        }

        private async Task SendLocalPublickeyAsync(Socket client)
        {
            if (client == null)
            {
                throw new ArgumentNullException("[ECDH] передан пустой сокет client");
            }

            if (!client.Connected)
            {
                throw new InvalidOperationException("[ECDH] Соединение не установлено");
            }

            try
            {
                KeyGeneration();
                byte[] buffer= GetPublicKeyBytes();
                await client.SendAsync(buffer);
                
                _cryptoLogger.Information("публичный ключ отправлен");
            }
            catch (Exception ex)
            {
                _cryptoLogger.Error("{ex}");
                throw;
            }
        }

        private async Task<PublicKey> ReceiveRemotePublicKeyAsync(Socket client)
        {
            if (client==null)
            {
                throw new ArgumentNullException("[ECDH] передан пустой сокет client");
            }

            if (!client.Connected)
            {
                throw new InvalidOperationException("[ECDH] Соединение не установлено");
            }

            byte[] buffer = new byte[32];
            try
            {
                await client.ReceiveAsync(buffer, SocketFlags.None);
                _cryptoLogger.Information("публичный ключ получен");
                return ImportPublicKey(buffer);

            }
            catch (Exception ex)
            {
                _cryptoLogger.Error("{Ex}", ex);
                throw;
            }
        }
        
        
        //fix: перенести метод с зависимостями в класс AES
        public async Task<byte[]> CreateAesKey(Socket client)
        {
            if (client == null || !client.Connected)
                throw new InvalidOperationException("[ECDH] Соединение не установлено");

            // запускаем отправку своего ключа и чтение чужого параллельно
            // это исключает застревание, независимо от того кто сервер а кто клиент
            var sendTask = SendLocalPublickeyAsync(client);
            var receiveTask = ReceiveRemotePublicKeyAsync(client);

            await Task.WhenAll(sendTask, receiveTask);

            PublicKey remotePublicKey = await receiveTask;
            return CreateSecret(remotePublicKey);
        }
    }
}