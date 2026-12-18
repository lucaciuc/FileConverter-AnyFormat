// <copyright file="RawData.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;

    /// <summary>
    /// The last resort conversions: they take the bytes of any file for samples, pixels or characters.
    /// </summary>
    public static class RawData
    {
        private const int SampleRate = 44100;
        private const int MaximumSoundLength = SampleRate * 60 * 10;

        private const int BytesPerPixel = 3;
        private const int MinimumPictureSize = 512;
        private const int MaximumPictureSize = 2048;

        private const int TextDetectionLength = 64 * 1024;
        private const int MaximumDumpLength = 256 * 1024;
        private const int BytesPerDumpLine = 16;

        /// <summary>
        /// Check whether a file contains text, whatever its extension is.
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <returns>Returns true if the beginning of the file is text.</returns>
        public static bool IsText(string filePath)
        {
            try
            {
                return RawData.GetTextEncoding(RawData.ReadBytes(filePath, RawData.TextDetectionLength)) != null;
            }
            catch (Exception exception)
            {
                // The conversion will report the error.
                Diagnostics.Debug.Log($"Can't read '{filePath}': {exception.Message}");
                return false;
            }
        }

        /// <summary>
        /// Take each byte for a sample of sound. The sound lasts 10 minutes at most.
        /// </summary>
        /// <param name="inputFilePath">The file to convert.</param>
        /// <param name="outputFilePath">The wav file.</param>
        public static void ConvertToSound(string inputFilePath, string outputFilePath)
        {
            byte[] samples = RawData.ReadBytes(inputFilePath, RawData.MaximumSoundLength);

            // Repeat small files until the sound is long enough to be heard, and encoded.
            int repetitions = Math.Max(1, (RawData.SampleRate + samples.Length - 1) / samples.Length);
            int length = samples.Length * repetitions;
            using (BinaryWriter writer = new BinaryWriter(File.Create(outputFilePath)))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + length + (length % 2));
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Channels
                writer.Write(RawData.SampleRate);
                writer.Write(RawData.SampleRate); // Bytes per second
                writer.Write((short)1); // Bytes per sample
                writer.Write((short)8); // Bits per sample
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(length);
                for (int index = 0; index < repetitions; index++)
                {
                    writer.Write(samples);
                }

                if (length % 2 != 0)
                {
                    writer.Write((byte)0);
                }
            }
        }

        /// <summary>
        /// Take each group of 3 bytes for a pixel. The picture has 2048 x 2048 pixels at most.
        /// </summary>
        /// <param name="inputFilePath">The file to convert.</param>
        /// <param name="outputFilePath">The png file.</param>
        public static void ConvertToPicture(string inputFilePath, string outputFilePath)
        {
            byte[] bytes = RawData.ReadBytes(inputFilePath, RawData.MaximumPictureSize * RawData.MaximumPictureSize * RawData.BytesPerPixel);

            // Enlarge the pixels of small files.
            int size = (int)Math.Ceiling(Math.Sqrt(Math.Ceiling(bytes.Length / (double)RawData.BytesPerPixel)));
            int scale = Math.Max(1, RawData.MinimumPictureSize / size);
            int stride = size * scale * RawData.BytesPerPixel;
            byte[] pixels = new byte[stride * size * scale];
            for (int index = 0; index < bytes.Length; index++)
            {
                int pixel = index / RawData.BytesPerPixel;
                int left = pixel % size * scale;
                int top = pixel / size * scale;
                for (int y = top; y < top + scale; y++)
                {
                    for (int x = left; x < left + scale; x++)
                    {
                        pixels[(y * stride) + (x * RawData.BytesPerPixel) + (index % RawData.BytesPerPixel)] = bytes[index];
                    }
                }
            }

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(size * scale, size * scale, 96, 96, PixelFormats.Rgb24, null, pixels, stride)));
            using (FileStream file = File.Create(outputFilePath))
            {
                encoder.Save(file);
            }
        }

        /// <summary>
        /// Keep the text of the files that contain some, and write the value of each byte for the other ones (256 KB at most).
        /// </summary>
        /// <param name="inputFilePath">The file to convert.</param>
        /// <param name="outputFilePath">The text file.</param>
        public static void ConvertToText(string inputFilePath, string outputFilePath)
        {
            byte[] bytes = RawData.ReadBytes(inputFilePath, RawData.MaximumDumpLength);
            Encoding encoding = RawData.GetTextEncoding(bytes.Take(RawData.TextDetectionLength).ToArray());
            if (encoding != null)
            {
                using (StreamReader reader = new StreamReader(inputFilePath, encoding))
                using (StreamWriter writer = new StreamWriter(outputFilePath))
                {
                    char[] buffer = new char[RawData.TextDetectionLength];
                    for (int count = reader.Read(buffer, 0, buffer.Length); count > 0; count = reader.Read(buffer, 0, buffer.Length))
                    {
                        writer.Write(buffer, 0, count);
                    }
                }

                return;
            }

            using (StreamWriter writer = new StreamWriter(outputFilePath))
            {
                for (int offset = 0; offset < bytes.Length; offset += RawData.BytesPerDumpLine)
                {
                    int count = Math.Min(RawData.BytesPerDumpLine, bytes.Length - offset);
                    string values = BitConverter.ToString(bytes, offset, count).Replace('-', ' ').PadRight((RawData.BytesPerDumpLine * 3) - 1);
                    string characters = new string(bytes.Skip(offset).Take(count).Select(value => value >= 32 && value < 127 ? (char)value : '.').ToArray());
                    writer.WriteLine($"{offset:X8}  {values}  {characters}");
                }

                long length = new FileInfo(inputFilePath).Length;
                if (length > bytes.Length)
                {
                    writer.WriteLine($"... ({bytes.Length} / {length} bytes)");
                }
            }
        }

        private static byte[] ReadBytes(string filePath, int maximumLength)
        {
            using (FileStream file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (file.Length == 0)
                {
                    throw new Exception(Properties.Resources.ErrorEmptyInputFile);
                }

                byte[] bytes = new byte[Math.Min(file.Length, maximumLength)];
                int count = 0;
                while (count < bytes.Length)
                {
                    int readCount = file.Read(bytes, count, bytes.Length - count);
                    if (readCount == 0)
                    {
                        throw new EndOfStreamException();
                    }

                    count += readCount;
                }

                return bytes;
            }
        }

        private static Encoding GetTextEncoding(byte[] bytes)
        {
            if (bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
            {
                return bytes[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode;
            }

            // Text has no control characters, except tabulations, new lines, form feeds and escapes.
            if (bytes.Any(value => value < 32 && value != 9 && value != 10 && value != 12 && value != 13 && value != 27))
            {
                return null;
            }

            try
            {
                // The last character can be incomplete: don't flush the decoder.
                new UTF8Encoding(false, true).GetDecoder().GetCharCount(bytes, 0, bytes.Length, false);
                return Encoding.UTF8;
            }
            catch (DecoderFallbackException)
            {
                return Encoding.Default;
            }
        }
    }
}
