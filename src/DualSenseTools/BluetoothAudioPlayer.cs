using System.Diagnostics;
using System.Buffers.Binary;
using HidApi;
using OpusSharp.Core;
using OpusSharp.Core.Extensions;
using Wujek_Dualsense_API;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace DualSenseTools;

/// <summary>
/// Experimental Bluetooth speaker transport for DualSense.
/// Uses the controller's 0x32 audio initialization and 0x39 Opus output reports.
/// </summary>
internal static class BluetoothAudioPlayer
{
    private const int VendorId = 0x054C;
    private const int ProductId = 0x0CE6;
    private const int SampleRate = 48000;
    private const int Channels = 2;
    private const int FramesPerOpusPacket = 480;
    private const int SamplesPerOpusPacket = FramesPerOpusPacket * Channels;
    private const int OpusPacketBytes = 200;
    private const int FullReportLength = 547;
    private const int StateReportLength = 142;
    private const double ReportPeriodMs = 21.333333;

    public static void PlayMelody(string melody, TriggerType.TriggerModes triggerMode, int[] triggerValues, byte lightbarR, byte lightbarG, byte lightbarB)
    {
        float[] samples = CreateMelody(melody);
        int offset = 0;
        PlayStream(buffer =>
        {
            int count = Math.Min(buffer.Length, samples.Length - offset);
            if (count > 0) Array.Copy(samples, offset, buffer, 0, count);
            offset += Math.Max(0, count);
            return Math.Max(0, count);
        }, samples.Length / Channels, triggerMode, triggerValues, lightbarR, lightbarG, lightbarB, melody);
    }

    public static void PlayMp3(string path, TriggerType.TriggerModes triggerMode, int[] triggerValues, byte lightbarR, byte lightbarG, byte lightbarB)
    {
        using var reader = new Mp3FileReader(path);
        ISampleProvider source = reader.ToSampleProvider();
        if (source.WaveFormat.Channels == 1) source = new MonoToStereoSampleProvider(source);
        if (source.WaveFormat.Channels != Channels)
            throw new NotSupportedException("Поддерживаются MP3 с одним или двумя каналами.");
        source = new WdlResamplingSampleProvider(source, SampleRate);
        int totalFrames = Math.Max(1, (int)Math.Ceiling(reader.TotalTime.TotalSeconds * SampleRate));
        PlayStream(buffer => source.Read(buffer, 0, buffer.Length), totalFrames,
            triggerMode, triggerValues, lightbarR, lightbarG, lightbarB, "mp3");
    }

    private static void PlayStream(
        Func<float[], int> readSamples,
        int totalFrames,
        TriggerType.TriggerModes triggerMode,
        int[] triggerValues,
        byte lightbarR,
        byte lightbarG,
        byte lightbarB,
        string rumbleProfile)
    {
        using var device = new Device(VendorId, ProductId);
        using var encoder = new OpusEncoder(
            SampleRate,
            Channels,
            OpusPredefinedValues.OPUS_APPLICATION_AUDIO);

        encoder.SetExpertFrameDuration(OpusPredefinedValues.OPUS_FRAMESIZE_10_MS);
        encoder.SetBitRate(OpusPacketBytes * 8 * 100);
        encoder.SetVbr(false);

        byte sequence = 0;
        byte packetCounter = 0;
        for (int i = 0; i < 8; i++)
        {
            device.Write(BuildStateReport(ref sequence, speakerVolume: 100));
            Thread.Sleep(20);
        }

        var silence = new float[SamplesPerOpusPacket * 2];
        for (int i = 0; i < 5; i++)
        {
            device.Write(BuildAudioReport(encoder, silence, ref sequence, ref packetCounter));
            Thread.Sleep(21);
        }

        int framesPerReport = FramesPerOpusPacket * 2;
        int reportCount = (int)Math.Ceiling(totalFrames / (double)framesPerReport);
        var clock = Stopwatch.StartNew();
        for (int reportIndex = 0; reportIndex < reportCount; reportIndex++)
        {
            var reportSamples = new float[framesPerReport * Channels];
            readSamples(reportSamples);
            double elapsedSeconds = reportIndex * ReportPeriodMs / 1000.0;
            byte rumble = rumbleProfile == "mp3" ? (byte)0 : GetRumbleLevel(rumbleProfile, elapsedSeconds);
            device.Write(BuildRumbleReport(rumble, triggerMode, triggerValues, lightbarR, lightbarG, lightbarB, ref sequence));
            device.Write(BuildAudioReport(encoder, reportSamples, ref sequence, ref packetCounter));

            long targetTicks = (long)((reportIndex + 1) * ReportPeriodMs * Stopwatch.Frequency / 1000.0);
            while (clock.ElapsedTicks < targetTicks)
                Thread.SpinWait(64);
        }

        device.Write(BuildRumbleReport(0, triggerMode, triggerValues, lightbarR, lightbarG, lightbarB, ref sequence));
        for (int i = 0; i < 8; i++)
        {
            device.Write(BuildAudioReport(encoder, silence, ref sequence, ref packetCounter));
            Thread.Sleep(21);
        }
    }

    private static byte[] BuildStateReport(ref byte sequence, int speakerVolume)
    {
        var report = new byte[StateReportLength];
        report[0] = 0x32;
        report[1] = NextSequenceByte(ref sequence);
        report[2] = 0x90;
        report[3] = 0x3F;

        // SetStateData starts at byte 4.
        report[4] = 0xB0; // allow headphone volume, speaker volume and audio control
        report[5] = 0x82;
        report[8] = (byte)Math.Clamp(speakerVolume, 0, 127);
        report[9] = (byte)Math.Clamp(speakerVolume, 0, 127);
        report[10] = 0x40;
        report[11] = 0x00; // route audio to the internal speaker
        report[13] = 0x00; // microphone unmuted
        report[41] = 0x03; // modest speaker preamp setting
        FillSonyCrc(report);
        return report;
    }

    private static byte[] BuildAudioReport(
        OpusEncoder encoder,
        float[] samples,
        ref byte sequence,
        ref byte packetCounter)
    {
        if (samples.Length != SamplesPerOpusPacket * 2)
            throw new ArgumentException("Expected two stereo Opus frames per report.", nameof(samples));

        var report = new byte[FullReportLength];
        report[0] = 0x39;
        report[1] = NextSequenceByte(ref sequence);
        report[2] = 0x91;
        report[3] = 0x06;
        report[4] = 0x7E;
        report[5] = 64;
        report[6] = 64;
        report[7] = 64;
        report[8] = 64;

        unchecked { packetCounter += 2; }
        report[9] = packetCounter;
        report[10] = 0xD2;
        report[11] = 64;
        report[140] = 0xD3; // speaker packet type 0x13 plus full-report flags
        report[141] = OpusPacketBytes;

        var frame = new float[SamplesPerOpusPacket];
        var encoded = new byte[OpusPacketBytes];

        for (int packet = 0; packet < 2; packet++)
        {
            Array.Copy(samples, packet * SamplesPerOpusPacket, frame, 0, SamplesPerOpusPacket);
            Array.Clear(encoded);
            int encodedBytes = encoder.Encode(frame, FramesPerOpusPacket, encoded, OpusPacketBytes);
            if (encodedBytes <= 0 || encodedBytes > OpusPacketBytes)
                throw new InvalidOperationException("The Opus encoder returned an invalid packet size.");

            Array.Copy(encoded, 0, report, packet == 0 ? 142 : 342, OpusPacketBytes);
        }

        FillSonyCrc(report);
        return report;
    }

    private static byte[] BuildRumbleReport(byte rumble, TriggerType.TriggerModes triggerMode, int[] triggerValues, byte lightbarR, byte lightbarG, byte lightbarB, ref byte sequence)
    {
        if (triggerValues is null || triggerValues.Length < 7)
            throw new ArgumentException("Seven trigger values are required.", nameof(triggerValues));

        var report = new byte[78];
        report[0] = 0x31;
        report[1] = NextSequenceByte(ref sequence);
        report[2] = 0x10;
        report[3] = rumble == 0 ? (byte)0x00 : (byte)0x03;
        report[4] = 0x17; // keep mic LED, power-save, lightbar and player LED output fields valid
        report[5] = rumble;
        report[6] = rumble;

        // Adaptive trigger bytes in the Bluetooth report are shifted by the 3-byte BT header.
        report[14] = (byte)triggerMode;
        for (int i = 0; i < 6; i++) report[15 + i] = (byte)Math.Clamp(triggerValues[i], 0, 255);
        report[23] = (byte)Math.Clamp(triggerValues[6], 0, 255);
        report[25] = (byte)triggerMode;
        for (int i = 0; i < 6; i++) report[26 + i] = (byte)Math.Clamp(triggerValues[i], 0, 255);
        report[34] = (byte)Math.Clamp(triggerValues[6], 0, 255);

        // Preserve the selected lightbar color while sending Bluetooth rumble reports.
        report[41] = 0x02;
        report[44] = 0x00;
        report[45] = 0x00; // high brightness
        report[46] = 0x00; // player LED off
        report[47] = lightbarR;
        report[48] = lightbarG;
        report[49] = lightbarB;

        FillSonyCrc(report);
        return report;
    }

    private static byte GetRumbleLevel(string melody, double elapsedSeconds)
    {
        (double Frequency, double Duration)[] notes = melody switch
        {
            "arcade" => new[] { (784d, .14), (988d, .14), (1175d, .14), (1568d, .28), (1175d, .14), (1568d, .35) },
            "alarm" => new[] { (880d, .18), (660d, .18), (880d, .18), (660d, .18), (1046d, .32) },
            _ => new[] { (523.25d, .20), (659.25d, .20), (783.99d, .20), (1046.5d, .38), (783.99d, .20), (1046.5d, .38) }
        };

        double cursor = 0;
        foreach (var note in notes)
        {
            if (elapsedSeconds >= cursor && elapsedSeconds < cursor + note.Duration)
            {
                double position = elapsedSeconds - cursor;
                if (position < .025 || note.Duration - position < .035) return 0;
                return (byte)Math.Clamp(145 + (int)(note.Frequency / 1568d * 100d), 0, 245);
            }
            cursor += note.Duration + .055;
        }
        return 0;
    }

    private static float[] CreateMelody(string melody)
    {
        (double Frequency, double Duration)[] notes = melody switch
        {
            "arcade" => new[] { (784d, .14), (988d, .14), (1175d, .14), (1568d, .28), (1175d, .14), (1568d, .35) },
            "alarm" => new[] { (880d, .18), (660d, .18), (880d, .18), (660d, .18), (1046d, .32) },
            _ => new[] { (523.25d, .20), (659.25d, .20), (783.99d, .20), (1046.5d, .38), (783.99d, .20), (1046.5d, .38) }
        };

        var output = new List<float>();
        foreach (var note in notes)
        {
            int frames = (int)(note.Duration * SampleRate);
            for (int i = 0; i < frames; i++)
            {
                double t = i / (double)SampleRate;
                double fadeIn = Math.Min(1.0, i / 600.0);
                double fadeOut = Math.Min(1.0, (frames - i) / 1800.0);
                float sample = (float)(Math.Sin(2 * Math.PI * note.Frequency * t) * 0.12 * fadeIn * fadeOut);
                output.Add(sample);
                output.Add(sample);
            }

            int pauseFrames = (int)(0.055 * SampleRate);
            for (int i = 0; i < pauseFrames; i++)
            {
                output.Add(0f);
                output.Add(0f);
            }
        }

        return output.ToArray();
    }

    private static byte NextSequenceByte(ref byte sequence)
    {
        byte result = (byte)(sequence << 4);
        sequence = (byte)((sequence + 1) & 0x0F);
        return result;
    }

    private static void FillSonyCrc(byte[] report)
    {
        uint crc = ~0xEADA2D49u;
        for (int i = 0; i < report.Length - 4; i++)
        {
            crc ^= report[i];
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ (0xEDB88320u & (uint)-(int)(crc & 1));
        }

        BinaryPrimitives.WriteUInt32LittleEndian(
            report.AsSpan(report.Length - 4, 4),
            ~crc);
    }
}
