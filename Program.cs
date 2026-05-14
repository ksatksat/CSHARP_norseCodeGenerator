using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MorseCodeAudio
{
    class Program
    {
        // ─────────────────────────────────────────
        // MORSE CODE DICTIONARY
        // ─────────────────────────────────────────
        static readonly Dictionary<char, string> MorseMap = new()
        {
            {'A',".-"},   {'B',"-..."},{'C',"-.-."}, {'D',"-.." },
            {'E',"."},    {'F',"..-."},{'G',"--."},  {'H',"...."},
            {'I',".."},   {'J',".---"},{'K',"-.-"},  {'L',".-.."},
            {'M',"--"},   {'N',"-."},  {'O',"---"},  {'P',".--."},
            {'Q',"--.-"}, {'R',".-."},{'S',"..."},  {'T',"-"},
            {'U',"..-"},  {'V',"...-"},{'W',".--"}, {'X',"-..-"},
            {'Y',"-.--"}, {'Z',"--.."},
            {'0',"-----"},{'1',".----"},{'2',"..---"},{'3',"...--"},
            {'4',"....-"},{'5',"....."},{'6',"-...."},{'7',"--..."},
            {'8',"---.."},{'9',"----."},
            {'.',".-.-.-."},  {',',"--..--."},  {'?',"..--.."},
            {'!',"-.-.--"},   {'-',"-....-"},   {'/',"-..-."},
            {'@',".--.-."},   {'&',".-..."},    {':',"---..."},
            {'\'',".--.-."},  {'(',"-.--." },   {')',"-.--.-"}
        };

        // ─────────────────────────────────────────
        // AUDIO SETTINGS
        // ─────────────────────────────────────────
        const int    SampleRate  = 44100;   // Hz
        const double ToneFreq    = 700.0;   // Hz — classic Morse tone
        const int    WPM         = 15;      // words per minute

        // PARIS standard: 1 dot = 1200/WPM ms
        static int DotMs  => 1200 / WPM;
        static int DashMs => DotMs * 3;
        static int SymGap => DotMs;         // gap between dots/dashes
        static int CharGap => DotMs * 3;    // gap between characters
        static int WordGap => DotMs * 7;    // gap between words

        // ─────────────────────────────────────────
        // TEXT → MORSE STRING
        // ─────────────────────────────────────────
        static string TextToMorse(string text)
        {
            var sb = new StringBuilder();
            string upper = text.ToUpper();

            for (int i = 0; i < upper.Length; i++)
            {
                char c = upper[i];
                if (c == ' ')
                {
                    sb.Append("   ");   // word gap marker
                }
                else if (MorseMap.TryGetValue(c, out string? code))
                {
                    if (sb.Length > 0 && sb[^1] != ' ')
                        sb.Append(' '); // char separator
                    sb.Append(code);
                }
                // unknown chars are silently skipped
            }
            return sb.ToString().Trim();
        }

        // ─────────────────────────────────────────
        // WAV FILE GENERATION
        // ─────────────────────────────────────────
        static List<short> GenerateSamples(string morseString)
        {
            var samples = new List<short>();

            void AddTone(int ms)
            {
                int count = (int)(SampleRate * ms / 1000.0);
                for (int i = 0; i < count; i++)
                {
                    double t     = (double)i / SampleRate;
                    // apply 5ms fade in/out to avoid clicks
                    double fade  = Math.Min(1.0, Math.Min(i, count - i) / (SampleRate * 0.005));
                    double wave  = Math.Sin(2 * Math.PI * ToneFreq * t) * fade;
                    samples.Add((short)(wave * short.MaxValue * 0.8));
                }
            }

            void AddSilence(int ms)
            {
                int count = (int)(SampleRate * ms / 1000.0);
                for (int i = 0; i < count; i++)
                    samples.Add(0);
            }

            string[] parts = morseString.Split(' ');
            bool firstPart = true;

            foreach (string part in parts)
            {
                if (part == "")
                {
                    // double space = word gap (minus the char gaps already added)
                    AddSilence(WordGap - CharGap);
                    firstPart = true;
                    continue;
                }

                if (!firstPart)
                    AddSilence(CharGap);
                firstPart = false;

                for (int i = 0; i < part.Length; i++)
                {
                    if (i > 0) AddSilence(SymGap);

                    if (part[i] == '.')
                        AddTone(DotMs);
                    else if (part[i] == '-')
                        AddTone(DashMs);
                }
            }

            return samples;
        }

        static void WriteWav(string filePath, List<short> samples)
        {
            using var fs = new FileStream(filePath, FileMode.Create);
            using var bw = new BinaryWriter(fs);

            int dataSize    = samples.Count * 2;
            int chunkSize   = 36 + dataSize;
            short channels  = 1;
            short bitDepth  = 16;
            int byteRate    = SampleRate * channels * bitDepth / 8;
            short blockAlign = (short)(channels * bitDepth / 8);

            // RIFF header
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(chunkSize);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));

            // fmt sub-chunk
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);           // sub-chunk size
            bw.Write((short)1);     // PCM format
            bw.Write(channels);
            bw.Write(SampleRate);
            bw.Write(byteRate);
            bw.Write(blockAlign);
            bw.Write(bitDepth);

            // data sub-chunk
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataSize);
            foreach (short s in samples)
                bw.Write(s);
        }

        // ─────────────────────────────────────────
        // DISPLAY HELPERS
        // ─────────────────────────────────────────
        static void PrintMorseVisual(string text, string morseString)
        {
            Console.WriteLine("\n  ┌─────────────────────────────────────────────────────┐");
            Console.WriteLine("  │  Morse Code Output                                   │");
            Console.WriteLine("  ├─────────────────────────────────────────────────────┤");

            string[] words       = text.ToUpper().Split(' ');
            string[] morseParts  = morseString.Split("   "); // triple-space = word gap

            for (int w = 0; w < words.Length && w < morseParts.Length; w++)
            {
                string word  = words[w];
                string morse = morseParts[w].Trim();

                // per-character breakdown
                string[] morseChars = morse.Split(' ');
                Console.Write("  │  ");
                for (int c = 0; c < word.Length && c < morseChars.Length; c++)
                {
                    Console.Write($"{word[c]}:{morseChars[c]}  ");
                }
                Console.WriteLine();
            }
            Console.WriteLine("  ├─────────────────────────────────────────────────────┤");
            Console.WriteLine($"  │  Full: {morseString.PadRight(46)}│");
            Console.WriteLine("  └─────────────────────────────────────────────────────┘");
        }

        static void PrintStats(string text, string morseString, int durationMs, string filePath)
        {
            int dots  = 0, dashes = 0;
            foreach (char c in morseString) { if (c == '.') dots++; else if (c == '-') dashes++; }

            Console.WriteLine("\n  ┌──────────────────────────────┐");
            Console.WriteLine("  │  Stats                        │");
            Console.WriteLine("  ├──────────────────────────────┤");
            Console.WriteLine($"  │  Input chars   : {text.Length,-13}│");
            Console.WriteLine($"  │  Speed         : {WPM} WPM         │");
            Console.WriteLine($"  │  Tone freq     : {ToneFreq} Hz       │");
            Console.WriteLine($"  │  Dots          : {dots,-13}│");
            Console.WriteLine($"  │  Dashes        : {dashes,-13}│");
            Console.WriteLine($"  │  Duration      : {durationMs / 1000.0:F1}s          │");
            Console.WriteLine($"  │  Saved to      : {Path.GetFileName(filePath),-13}│");
            Console.WriteLine("  └──────────────────────────────┘");
        }

        // ─────────────────────────────────────────
        // MAIN
        // ─────────────────────────────────────────
        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            Console.WriteLine("╔══════════════════════════════════════════╗");
            Console.WriteLine("║     C# Morse Code Audio Generator 🎵     ║");
            Console.WriteLine("╚══════════════════════════════════════════╝");
            Console.WriteLine($"  Speed: {WPM} WPM  |  Tone: {ToneFreq}Hz  |  Sample: {SampleRate}Hz\n");

            while (true)
            {
                Console.Write("  Enter text (or 'quit' to exit): ");
                string? input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input)) continue;
                if (input.Trim().ToLower() == "quit") break;

                // Convert to Morse
                string morseString = TextToMorse(input);

                if (string.IsNullOrWhiteSpace(morseString))
                {
                    Console.WriteLine("  ⚠ No recognisable characters found.\n");
                    continue;
                }

                // Show visual
                PrintMorseVisual(input, morseString);

                // Generate audio
                Console.WriteLine("\n  ⏳ Generating audio...");
                var samples    = GenerateSamples(morseString);
                int durationMs = (int)(samples.Count * 1000.0 / SampleRate);

                // Save WAV
                string safe     = string.Concat(input.Split(Path.GetInvalidFileNameChars()));
                safe            = safe.Length > 20 ? safe[..20] : safe;
                string filePath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    $"morse_{safe.Replace(' ', '_')}.wav");

                WriteWav(filePath, samples);

                // Stats
                PrintStats(input, morseString, durationMs, filePath);
                Console.WriteLine($"\n  ✔ WAV file saved! Open it with any audio player.\n");
                Console.WriteLine("  ─────────────────────────────────────────\n");
            }

            Console.WriteLine("\n  73 de C# (that's Morse for 'best regards')! 👋");
        }
    }
}