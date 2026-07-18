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
            string backupPath = Path.Combine(directoryPath, $"{fileName}.bak-{Guid.NewGuid():N}");
            bool preserveBackup = false;

            try
            {
                fileSystem.WriteAllText(temporaryPath, JsonUtility.ToJson(value, true), Utf8WithoutBom);
                if (!fileSystem.FileExists(destinationPath))
                {
                    fileSystem.MoveFile(temporaryPath, destinationPath);
                    return;
                }

                try
                {
                    fileSystem.ReplaceFile(temporaryPath, destinationPath);
                }
                catch (PlatformNotSupportedException)
                {
                    ReplaceWithFallback(
                        fileSystem,
                        temporaryPath,
                        destinationPath,
                        backupPath,
                        out preserveBackup);
                }
            }
            finally
            {
                TryDelete(fileSystem, temporaryPath);
                if (!preserveBackup)
                {
                    TryDelete(fileSystem, backupPath);
                }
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
                T parsed = JsonUtility.FromJson<T>(File.ReadAllText(path, Utf8WithoutBom));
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

        private static void ReplaceWithFallback(
            IAtomicFileSystem fileSystem,
            string temporaryPath,
            string destinationPath,
            string backupPath,
            out bool preserveBackup)
        {
            preserveBackup = false;
            bool destinationMovedToBackup = false;
            try
            {
                fileSystem.MoveFile(destinationPath, backupPath);
                destinationMovedToBackup = true;
                fileSystem.MoveFile(temporaryPath, destinationPath);
                fileSystem.DeleteFile(backupPath);
            }
            catch
            {
                if (!destinationMovedToBackup)
                {
                    throw;
                }

                try
                {
                    if (fileSystem.FileExists(destinationPath))
                    {
                        fileSystem.DeleteFile(destinationPath);
                    }

                    fileSystem.MoveFile(backupPath, destinationPath);
                }
                catch
                {
                    preserveBackup = true;
                }

                throw;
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
