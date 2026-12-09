using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace _321_MediaPlayer
{
    /// <summary>
    /// Configuration locale de l'application (dossier média, identité réseau).
    /// </summary>
    internal static class AppSettings
    {
        private static readonly string SettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "321-MediaPlayer");

        private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Dossier média enregistré (null tant que l'utilisateur n'a rien choisi).
        /// </summary>
        public static string? MediaFolder { get; private set; }

        /// <summary>
        /// Nom du pair proposé aux autres utilisateurs du réseau.
        /// </summary>
        public static string PeerName { get; private set; } = Environment.MachineName;

        /// <summary>
        /// Vrai si un dossier a été enregistré et existe encore sur le disque.
        /// </summary>
        public static bool HasLibrary =>
            !string.IsNullOrWhiteSpace(MediaFolder) && Directory.Exists(MediaFolder);

        private sealed class SettingsData
        {
            public string? MediaFolder { get; set; }

            public string? PeerName { get; set; }
        }

        static AppSettings()
        {
            Load();
        }

        private static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    return;
                }

                SettingsData? data = JsonSerializer.Deserialize<SettingsData>(
                    File.ReadAllText(SettingsPath),
                    JsonOptions);

                if (data == null)
                {
                    return;
                }

                MediaFolder = string.IsNullOrWhiteSpace(data.MediaFolder) ? null : data.MediaFolder;
                PeerName = string.IsNullOrWhiteSpace(data.PeerName) ? Environment.MachineName : data.PeerName;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Debug.WriteLine($"Lecture de la configuration impossible : {ex.Message}");

                MediaFolder = null;
                PeerName = Environment.MachineName;
            }
        }

        private static void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDirectory);

                SettingsData data = new SettingsData
                {
                    MediaFolder = MediaFolder,
                    PeerName = PeerName,
                };

                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data, JsonOptions));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Écriture de la configuration impossible : {ex.Message}");
            }
        }

        /// <summary>
        /// Mémorise le dossier média pour les prochains démarrages.
        /// </summary>
        public static void SaveMediaFolder(string folder)
        {
            MediaFolder = folder;
            Save();
        }

        /// <summary>
        /// Mémorise l'identité du pair (nom et port).
        /// </summary>
        public static void SavePeer(string name, int port)
        {
            PeerName = name;
            Save();
        }
    }
}
