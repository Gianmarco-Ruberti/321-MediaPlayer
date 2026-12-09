using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace _321_MediaPlayer
{
    /// <summary>
    /// Un média de la bibliothèque locale.
    /// </summary>
    internal sealed class MediaInfo
    {
        public MediaInfo(
            string path,
            string title,
            string artist,
            string album,
            string year,
            long durationMilliseconds,
            long bytes,
            bool tagged)
        {
            Path = path;
            Title = title;
            Artist = artist;
            Album = album;
            Year = year;
            DurationMilliseconds = durationMilliseconds;
            Bytes = bytes;
            Tagged = tagged;
        }

        public string Path { get; }

        public string Title { get; }

        public string Artist { get; }

        public string Album { get; }

        public string Year { get; }

        public long DurationMilliseconds { get; }

        public long Bytes { get; }

        /// <summary>
        /// Vrai si le titre ou l'artiste vient des métadonnées du fichier.
        /// </summary>
        public bool Tagged { get; }

        public string DurationText =>
            DurationMilliseconds > 0 ? MediaMetadata.FormatDuration(DurationMilliseconds) : "—";

        public string SizeText => MediaMetadata.FormatSize(Bytes);

        public string DisplayName =>
            string.IsNullOrWhiteSpace(Artist) ? Title : $"{Title} — {Artist}";

        public string SearchText => MediaMetadata.Normalize(Title + " " + Artist);
    }

    /// <summary>
    /// Lecture légère des métadonnées : ID3v2 pour les MP3, en-tête RIFF pour les WAV.
    /// </summary>
    internal static class MediaMetadata
    {
        private static readonly string[] SupportedExtensions =
        {
            ".mp3", ".mp2", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma", ".aiff", ".opus",
            ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".webm", ".wmv"
        };

        private static readonly int[] Mpeg1Bitrates =
        {
            0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0
        };

        private static readonly int[] Mpeg2Bitrates =
        {
            0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0
        };

        private static readonly int[] Mpeg1SampleRates = { 44100, 48000, 32000 };
        private static readonly int[] Mpeg2SampleRates = { 22050, 24000, 16000 };
        private static readonly int[] Mpeg25SampleRates = { 11025, 12000, 8000 };

        public static bool IsSupported(string path) =>
            SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

        public static MediaInfo Read(string path)
        {
            string fileName = Path.GetFileNameWithoutExtension(path);
            string title = fileName;
            string artist = string.Empty;
            string album = string.Empty;
            string year = string.Empty;
            long duration = 0;

            // Avant toute lecture de tag, le nom de fichier fournit un titre, un
            // artiste et une année : les tags écrasent ces valeurs s'ils existent.
            SplitFileName(fileName, ref title, ref artist, ref year);

            if (artist.Length == 0)
            {
                artist = Directory.GetParent(path)?.Name ?? string.Empty;
            }

            string fallbackTitle = title;
            string fallbackArtist = artist;
            string fallbackYear = year;

            try
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();

                if (extension == ".mp3")
                {
                    ReadMp3(path, ref title, ref artist, ref album, ref year, ref duration);
                }
                else if (extension == ".wav")
                {
                    duration = ReadWaveDuration(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Métadonnées illisibles : on garde le nom de fichier comme titre.
            }

            long bytes = 0;

            try
            {
                bytes = new FileInfo(path).Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Taille inconnue.
            }

            bool tagged = !string.Equals(title, fallbackTitle, StringComparison.Ordinal) ||
                          !string.Equals(artist, fallbackArtist, StringComparison.Ordinal) ||
                          !string.Equals(year, fallbackYear, StringComparison.Ordinal) ||
                          album.Length > 0;

            return new MediaInfo(path, title, artist, album, year, duration, bytes, tagged);
        }

        /// <summary>
        /// Déduit titre, artiste et année d'un nom de fichier quand les tags manquent :
        /// « 07 - Artiste - Titre (1998) » donne « Titre », « Artiste » et « 1998 ».
        /// </summary>
        private static void SplitFileName(string fileName, ref string title, ref string artist, ref string year)
        {
            string working = fileName.Trim();
            int prefix = 0;

            while (prefix < working.Length && (char.IsDigit(working[prefix]) || working[prefix] == ' '))
            {
                prefix++;
            }

            // Numéro de piste en tête : « 07 - », « 07. », « 07_ ».
            if (prefix > 0 && prefix < working.Length && working[prefix] is '-' or '.' or '_')
            {
                working = working[(prefix + 1)..].Trim();
            }

            int separator = working.IndexOf(" - ", StringComparison.Ordinal);

            // Convention « Artiste - Titre » : le premier séparateur découpe le nom.
            if (separator > 0 && separator + 3 < working.Length)
            {
                artist = working[..separator].Trim();
                working = working[(separator + 3)..].Trim();
            }

            year = FindYear(working);

            if (year.Length == 4)
            {
                working = working.Replace($"({year})", " ", StringComparison.Ordinal)
                                 .Replace($"[{year}]", " ", StringComparison.Ordinal)
                                 .Trim()
                                 .TrimEnd('-', '_', '.', ' ');
            }

            if (working.Length > 0)
            {
                title = working;
            }
        }

        private static string FindYear(string value)
        {
            for (int index = 0; index + 4 <= value.Length; index++)
            {
                if (!char.IsDigit(value[index]) || !int.TryParse(value.AsSpan(index, 4), out int year))
                {
                    continue;
                }

                bool startsToken = index == 0 || !char.IsDigit(value[index - 1]);
                bool endsToken = index + 4 == value.Length || !char.IsDigit(value[index + 4]);

                if (startsToken && endsToken && year >= 1900 && year <= 2099)
                {
                    return value.Substring(index, 4);
                }
            }

            return string.Empty;
        }

        public static string FormatDuration(long milliseconds)
        {
            if (milliseconds < 0)
            {
                milliseconds = 0;
            }

            TimeSpan time = TimeSpan.FromMilliseconds(milliseconds);
            return $"{(int)time.TotalMinutes}:{time.Seconds:00}";
        }

        public static string FormatSize(long bytes)
        {
            string[] units = { "o", "Ko", "Mo", "Go" };
            double value = bytes;
            int unit = 0;

            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return unit == 0
                ? $"{value:0} {units[unit]}"
                : $"{value:0.#} {units[unit]}";
        }

        /// <summary>
        /// Minuscules sans accents, pour une recherche insensible à la casse et aux accents.
        /// </summary>
        public static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            string decomposed = value.Normalize(NormalizationForm.FormD);
            StringBuilder builder = new StringBuilder(decomposed.Length);

            foreach (char character in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
            }

            return builder.ToString();
        }

        // ------------------------------------------------------------------
        // MP3 : tags ID3v2 puis estimation de la durée
        // ------------------------------------------------------------------

        private static void ReadMp3(
            string path,
            ref string title,
            ref string artist,
            ref string album,
            ref string year,
            ref long duration)
        {
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using BinaryReader reader = new BinaryReader(stream);

            long audioStart = 0;

            if (stream.Length >= 10)
            {
                byte[] header = reader.ReadBytes(10);

                if (header.Length == 10 && header[0] == 'I' && header[1] == 'D' && header[2] == '3')
                {
                    long tagSize = ((long)header[6] << 21) | ((long)header[7] << 14) | ((long)header[8] << 7) | header[9];
                    bool hasFooter = header[3] >= 4 && (header[5] & 0x10) != 0;

                    audioStart = 10 + tagSize + (hasFooter ? 10 : 0);

                    stream.Position = 10;
                    ReadId3Frames(reader, tagSize, ref title, ref artist, ref album, ref year);
                }
            }

            if (stream.Length <= audioStart)
            {
                return;
            }

            stream.Position = audioStart;
            int available = (int)Math.Min(16384, stream.Length - audioStart);
            byte[] buffer = reader.ReadBytes(available);

            for (int index = 0; index + 3 < buffer.Length; index++)
            {
                if (buffer[index] != 0xFF || (buffer[index + 1] & 0xE0) != 0xE0)
                {
                    continue;
                }

                int version = (buffer[index + 1] >> 3) & 0x03;      // 3 = MPEG1, 2 = MPEG2, 0 = MPEG2.5
                int layer = (buffer[index + 1] >> 1) & 0x03;        // 1 = Layer III
                int bitrateIndex = (buffer[index + 2] >> 4) & 0x0F;
                int sampleRateIndex = (buffer[index + 2] >> 2) & 0x03;

                if (version == 1 || layer == 0 || bitrateIndex == 0 || bitrateIndex == 15 || sampleRateIndex == 3)
                {
                    continue;
                }

                int bitrate = (version == 3 ? Mpeg1Bitrates[bitrateIndex] : Mpeg2Bitrates[bitrateIndex]) * 1000;
                int[] sampleRates = version == 3
                    ? Mpeg1SampleRates
                    : version == 2 ? Mpeg2SampleRates : Mpeg25SampleRates;
                int sampleRate = sampleRates[sampleRateIndex];

                if (bitrate <= 0 || sampleRate <= 0)
                {
                    continue;
                }

                int samplesPerFrame = version == 3 ? 1152 : 576;
                long frames = ReadFrameCount(buffer, index, audioStart, stream.Length);

                duration = frames > 0
                    ? frames * samplesPerFrame * 1000 / sampleRate
                    : (stream.Length - (audioStart + index)) * 8 * 1000 / bitrate;

                return;
            }
        }

        private static long ReadFrameCount(byte[] buffer, int frameIndex, long audioStart, long streamLength)
        {
            int limit = Math.Min(buffer.Length - 4, frameIndex + 200);

            for (int index = frameIndex + 4; index <= limit; index++)
            {
                if (buffer[index] != 'X' && buffer[index] != 'I')
                {
                    continue;
                }

                bool isXing = buffer[index] == 'X' && buffer[index + 1] == 'i' && buffer[index + 2] == 'n' && buffer[index + 3] == 'g';
                bool isInfo = buffer[index] == 'I' && buffer[index + 1] == 'n' && buffer[index + 2] == 'f' && buffer[index + 3] == 'o';

                if (!isXing && !isInfo)
                {
                    continue;
                }

                int flagsIndex = index + 4;

                if (flagsIndex + 8 > buffer.Length)
                {
                    return 0;
                }

                int flags = (buffer[flagsIndex] << 24) | (buffer[flagsIndex + 1] << 16) |
                            (buffer[flagsIndex + 2] << 8) | buffer[flagsIndex + 3];

                if ((flags & 0x01) == 0)
                {
                    return 0;
                }

                int framesIndex = flagsIndex + 4;

                return (uint)((buffer[framesIndex] << 24) | (buffer[framesIndex + 1] << 16) |
                              (buffer[framesIndex + 2] << 8) | buffer[framesIndex + 3]);
            }

            return 0;
        }

        private static void ReadId3Frames(
            BinaryReader reader,
            long tagSize,
            ref string title,
            ref string artist,
            ref string album,
            ref string year)
        {
            long end = Math.Min(10 + tagSize, reader.BaseStream.Length);
            long position = 10;

            while (position + 10 <= end)
            {
                reader.BaseStream.Position = position;
                byte[] frame = reader.ReadBytes(10);

                if (frame.Length < 10 || frame[0] == 0)
                {
                    break;
                }

                string id = Encoding.ASCII.GetString(frame, 0, 4);
                int size = (frame[4] << 24) | (frame[5] << 16) | (frame[6] << 8) | frame[7];

                if (size <= 0 || position + 10 + size > end)
                {
                    break;
                }

                if (id is "TIT2" or "TPE1" or "TALB" or "TYER" or "TDRC")
                {
                    byte[] data = reader.ReadBytes(size);

                    if (data.Length == size)
                    {
                        string value = DecodeId3Text(data);

                        if (value.Length > 0)
                        {
                            switch (id)
                            {
                                case "TIT2":
                                    title = value;
                                    break;
                                case "TPE1":
                                    artist = value;
                                    break;
                                case "TALB":
                                    album = value;
                                    break;
                                case "TYER":
                                    year = value;
                                    break;
                                case "TDRC" when year.Length == 0:
                                    year = value.Length >= 4 ? value[..4] : value;
                                    break;
                            }
                        }
                    }
                }

                position += 10 + size;
            }
        }

        private static string DecodeId3Text(byte[] data)
        {
            if (data.Length < 2)
            {
                return string.Empty;
            }

            string value;

            try
            {
                value = data[0] switch
                {
                    1 => Encoding.Unicode.GetString(data, 1, data.Length - 1),
                    2 => Encoding.BigEndianUnicode.GetString(data, 1, data.Length - 1),
                    3 => Encoding.UTF8.GetString(data, 1, data.Length - 1),
                    _ => Encoding.Latin1.GetString(data, 1, data.Length - 1)
                };
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }

            int terminator = value.IndexOf('\0');

            if (terminator >= 0)
            {
                value = value[..terminator];
            }

            return value.Trim();
        }

        // ------------------------------------------------------------------
        // WAV : durée depuis l'en-tête RIFF
        // ------------------------------------------------------------------

        private static long ReadWaveDuration(string path)
        {
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using BinaryReader reader = new BinaryReader(stream);

            if (stream.Length < 44 || Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF")
            {
                return 0;
            }

            reader.ReadInt32();

            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE")
            {
                return 0;
            }

            int byteRate = 0;
            long dataSize = 0;

            while (stream.Position + 8 <= stream.Length)
            {
                string id = Encoding.ASCII.GetString(reader.ReadBytes(4));
                int size = reader.ReadInt32();
                long next = stream.Position + size + (size % 2);

                if (id == "fmt " && size >= 16)
                {
                    reader.ReadInt16();
                    reader.ReadInt16();
                    reader.ReadInt32();
                    byteRate = reader.ReadInt32();
                }
                else if (id == "data")
                {
                    dataSize = Math.Max(0, Math.Min(size, stream.Length - stream.Position));
                    break;
                }

                if (next <= stream.Position || next > stream.Length)
                {
                    break;
                }

                stream.Position = next;
            }

            return byteRate > 0 && dataSize > 0 ? dataSize * 1000 / byteRate : 0;
        }
    }
}
