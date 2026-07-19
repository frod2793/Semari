using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace GW_Devpirot.Automation.Multiplayer
{
    public static class MultiplayerAutomationProtocol
    {
        public const int CurrentVersion = 1;
    }

    public interface IAtomicFileSystem
    {
        void CreateDirectory(string path);
        void DeleteFile(string path);
        bool FileExists(string path);
        void MoveFile(string sourcePath, string destinationPath);
        void ReplaceFile(string sourcePath, string destinationPath);
        void WriteAllText(string path, string contents, Encoding encoding);
    }

    public sealed class PhysicalAtomicFileSystem : IAtomicFileSystem
    {
        public void CreateDirectory(string path) => Directory.CreateDirectory(path);

        public void DeleteFile(string path) => File.Delete(path);

        public bool FileExists(string path) => File.Exists(path);

        public void MoveFile(string sourcePath, string destinationPath) => File.Move(sourcePath, destinationPath);

        public void ReplaceFile(string sourcePath, string destinationPath) => File.Replace(sourcePath, destinationPath, null);

        public void WriteAllText(string path, string contents, Encoding encoding) =>
            File.WriteAllText(path, contents, encoding);
    }

    public static class MultiplayerAutomationJsonFile
    {
        private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(false);

        [Serializable]
        private sealed class ProtocolVersionEnvelope
        {
            public int ProtocolVersion;
        }

        public static void Write<T>(string path, T value, IAtomicFileSystem fileSystem = null)
            where T : class
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("JSON publication path is required.", nameof(path));
            }

            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            fileSystem = fileSystem ?? new PhysicalAtomicFileSystem();
            string destinationPath = Path.GetFullPath(path);
            string directoryPath = Path.GetDirectoryName(destinationPath);
            fileSystem.CreateDirectory(directoryPath);

            string fileName = Path.GetFileName(destinationPath);
            string temporaryPath = Path.Combine(directoryPath, $"{fileName}.tmp-{Guid.NewGuid():N}");

            try
            {
                fileSystem.WriteAllText(temporaryPath, JsonUtility.ToJson(value, true), Utf8WithoutBom);
                if (!fileSystem.FileExists(destinationPath))
                {
                    fileSystem.MoveFile(temporaryPath, destinationPath);
                    return;
                }

                fileSystem.ReplaceFile(temporaryPath, destinationPath);
            }
            finally
            {
                TryDelete(fileSystem, temporaryPath);
            }
        }

        public static bool TryRead<T>(
            string path,
            Func<T, string> validate,
            out T value,
            out string error)
            where T : class
        {
            if (validate == null)
            {
                throw new ArgumentNullException(nameof(validate));
            }

            value = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = $"JSON file does not exist: {path}";
                return false;
            }

            try
            {
                string json = File.ReadAllText(path, Utf8WithoutBom);
                ProtocolVersionEnvelope envelope = JsonUtility.FromJson<ProtocolVersionEnvelope>(json);
                if (envelope == null || envelope.ProtocolVersion == 0)
                {
                    error = "JSON file ProtocolVersion is missing.";
                    return false;
                }

                if (envelope.ProtocolVersion != MultiplayerAutomationProtocol.CurrentVersion)
                {
                    error = $"JSON file ProtocolVersion {envelope.ProtocolVersion} is unsupported.";
                    return false;
                }

                T parsed = JsonUtility.FromJson<T>(json);
                string validationError = validate(parsed);
                if (!string.IsNullOrEmpty(validationError))
                {
                    error = validationError;
                    return false;
                }

                value = parsed;
                return true;
            }
            catch (Exception exception)
            {
                error = $"JSON file could not be read: {exception.Message}";
                return false;
            }
        }

        private static void TryDelete(IAtomicFileSystem fileSystem, string path)
        {
            try
            {
                if (fileSystem.FileExists(path))
                {
                    fileSystem.DeleteFile(path);
                }
            }
            catch
            {
                // Cleanup failures must not obscure the publication failure.
            }
        }
    }
}
