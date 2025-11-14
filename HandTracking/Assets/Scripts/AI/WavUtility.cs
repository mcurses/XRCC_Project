using System;
using System.IO;
using UnityEngine;

namespace XRCC.AI
{
    /// <summary>
    /// Basic PCM16 WAV encoder/decoder helpers for converting between AudioClips and byte arrays.
    /// </summary>
    public static class WavUtility
    {
        private const int HeaderSize = 44;

        public static byte[] FromAudioClip(AudioClip clip)
        {
            if (clip == null)
            {
                return Array.Empty<byte>();
            }

            var samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);

            short[] intData = new short[samples.Length];
            byte[] bytesData = new byte[samples.Length * sizeof(short)];

            const float rescaleFactor = 32767;
            for (int i = 0; i < samples.Length; i++)
            {
                intData[i] = (short)Mathf.Clamp(samples[i] * rescaleFactor, short.MinValue, short.MaxValue);
                byte[] byteArr = BitConverter.GetBytes(intData[i]);
                byteArr.CopyTo(bytesData, i * sizeof(short));
            }

            using var memoryStream = new MemoryStream(HeaderSize + bytesData.Length);
            using var writer = new BinaryWriter(memoryStream);

            WriteHeader(writer, clip.samples, clip.channels, clip.frequency, bytesData.Length);
            writer.Write(bytesData);

            return memoryStream.ToArray();
        }

        public static AudioClip ToAudioClip(byte[] wavData, string clipName = "GeneratedClip")
        {
            if (wavData == null || wavData.Length < HeaderSize)
            {
                Debug.LogWarning("WAV data missing or too small to parse.");
                return null;
            }

            using var stream = new MemoryStream(wavData);
            using var reader = new BinaryReader(stream);

            // Chunk ID
            reader.ReadChars(4); // "RIFF"
            reader.ReadInt32(); // file size
            reader.ReadChars(4); // "WAVE"

            // Find "fmt " chunk
            var fmtChunk = new string(reader.ReadChars(4));
            if (fmtChunk != "fmt ")
            {
                Debug.LogError("Invalid WAV header (missing fmt chunk).");
                return null;
            }

            int subChunk1 = reader.ReadInt32();
            short audioFormat = reader.ReadInt16();
            short channels = reader.ReadInt16();
            int sampleRate = reader.ReadInt32();
            reader.ReadInt32(); // byteRate
            reader.ReadInt16(); // blockAlign
            short bitsPerSample = reader.ReadInt16();

            if (audioFormat != 1 || bitsPerSample != 16)
            {
                Debug.LogError("Only PCM16 WAV files are supported.");
                return null;
            }

            // Skip any extra fmt bytes
            if (subChunk1 > 16)
            {
                reader.ReadBytes(subChunk1 - 16);
            }

            // Find data chunk
            string dataChunkId = new string(reader.ReadChars(4));
            while (dataChunkId != "data")
            {
                int chunkSize = reader.ReadInt32();
                reader.ReadBytes(chunkSize);
                dataChunkId = new string(reader.ReadChars(4));
            }

            int dataSize = reader.ReadInt32();
            byte[] data = reader.ReadBytes(dataSize);

            int sampleCount = dataSize / (bitsPerSample / 8);
            float[] floatData = new float[sampleCount];

            const float rescale = 1f / 32767f;
            for (int i = 0; i < sampleCount; i++)
            {
                short sample = BitConverter.ToInt16(data, i * sizeof(short));
                floatData[i] = sample * rescale;
            }

            int samplesPerChannel = sampleCount / channels;
            var clip = AudioClip.Create(clipName, samplesPerChannel, channels, sampleRate, false);
            clip.SetData(floatData, 0);
            return clip;
        }

        private static void WriteHeader(BinaryWriter writer, int samples, int channels, int sampleRate, int byteCount)
        {
            int blockAlign = channels * sizeof(short);
            int byteRate = sampleRate * blockAlign;

            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(HeaderSize + byteCount - 8);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16); // Subchunk1Size for PCM
            writer.Write((short)1); // AudioFormat PCM
            writer.Write((short)channels);
            writer.Write(sampleRate);
            writer.Write(byteRate);
            writer.Write((short)blockAlign);
            writer.Write((short)16); // Bits per sample
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(byteCount);
        }
    }
}
