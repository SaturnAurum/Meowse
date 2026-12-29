using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;

sealed class Effects : IDisposable
{
    readonly Dictionary<string, SoundPlayer> players = new Dictionary<string, SoundPlayer>();
    readonly bool silent;
    string previous = "", playing = "";
    double lastPat = -1, lastVoice = -1, lastSleep = -10, sleepStart;
    public int Volume
    {
        get; private set;
    }
    public readonly HashSet<string> Tested = new HashSet<string>();
    public static readonly string[] Names = { "meow", "chirp", "pat", "tap", "both", "rub", "drop", "roll", "fall", "purr", "sleep" };
#if !INDEPENDENT
    // Separate from Names, which the ordinary cursor demo checks for coverage.
    static readonly string[] PetNames = { "purr", "trill", "mew", "question" };
    readonly Dictionary<string,short[]> petClips = new Dictionary<string,short[]>();
    readonly PetAudio petAudio = new PetAudio();
#endif

    public Effects(bool testing)
    {
        silent = testing;
    }
    public void SetVolume(int level)
    {
        Dispose();
        Volume = level;
        if (level == 0)
            return;
        foreach (string name in Names)
        {
            var player = new SoundPlayer(new MemoryStream(LoadPcm(name,level), false));
            player.Load();
            players.Add(name, player);
        }
#if !INDEPENDENT
        foreach (string cue in PetNames)
        {
            byte[] data = LoadPcm("pet_" + cue,level);
            if (BitConverter.ToUInt16(data,22)!=1 || BitConverter.ToUInt32(data,24)!=24000)
                throw new InvalidDataException("Expected mono 24 kHz: " + cue);
            var samples = new short[(data.Length-44)/2];
            Buffer.BlockCopy(data,44,samples,0,data.Length-44);
            petClips.Add(cue,samples);
        }
#endif
    }
    static byte[] LoadPcm(string name,int level)
    {
        using (var source = typeof(Effects).Assembly.GetManifestResourceStream(name + ".wav"))
        {
            if (source == null)
                throw new InvalidDataException(name);
            byte[] pcm;
            using (var input = new BinaryReader(source))
                pcm = input.ReadBytes((int)source.Length);
            if (pcm.Length < 48 || BitConverter.ToUInt32(pcm, 36) != 0x61746164 || BitConverter.ToInt16(pcm, 34) != 16)
                throw new InvalidDataException("Expected PCM16 WAV: " + name);
            for (int i = 44; i < pcm.Length - 1; i += 2)
            {
                int sample = BitConverter.ToInt16(pcm, i) * level / 100;
                pcm[i] = (byte)sample;
                pcm[i + 1] = (byte)(sample >> 8);
            }
            return pcm;
        }
    }
#if !INDEPENDENT
    public void Pet(string cue)
    {
        if (String.IsNullOrEmpty(cue)) return;
        if (cue == "stop") { petAudio.Set(null,false); return; }
        short[] samples;
        if (Volume == 0 || !petClips.TryGetValue(cue,out samples)) return;
        if (silent) { Tested.Add("pet_" + cue); return; }
        petAudio.Set(samples,cue == "purr");
    }
#endif
    void Play(string name)
    {
        if (Volume == 0)
            return;
        if (silent)
        {
            Tested.Add(name);
            return;
        }
        playing = name;
        try
        {
            players[name].Play();
        }
        catch (InvalidOperationException) { playing = ""; }
    }
    public void Step(string state, double now, bool orange, int hit, bool voice)
    {
        if (state != previous)
        {
            if (playing == "sleep" || playing == "purr" || playing == "roll")
                Stop();
            if (previous == "stretch" && state != "spinFall")
                Play("drop");
            switch (state)
            {
                case "stretch":
                    Play("rub");
                    break;
                case "spinFall":
                    Play("fall");
                    break;
                case "roll":
                    Play("roll");
                    break;
                case "purr360":
                    Play("purr");
                    break;
                case "sleep":
                    sleepStart = now;
                    lastSleep = now - 4;
                    break;
                case "meow":
                    voice = true;
                    break;
            }
            previous = state;
        }
        if (state == "sleep" && now - lastSleep > 3.5 && now - sleepStart < 14)
        {
            lastSleep = now;
            Play("sleep");
        }
        if (hit > 0 && now - lastPat > .105)
        {
            lastPat = now;
            Play(hit == 3 ? "both" : hit == 2 ? "tap" : "pat");
        }
        if (voice && now - lastVoice > .52)
        {
            lastVoice = now;
            Play(orange ? "chirp" : "meow");
        }
    }
    public void Stop()
    {
#if !INDEPENDENT
        petAudio.Set(null,false);
#endif
        if (playing != "")
            players[playing].Stop();
        playing = "";
        previous = "";
    }
    public void Dispose()
    {
        Stop();
        foreach (var sound in players.Values)
        {
            var stream = sound.Stream;
            sound.Dispose();
            stream.Dispose();
        }
        players.Clear();
#if !INDEPENDENT
        petClips.Clear();
#endif
    }
}

#if !INDEPENDENT
// SoundPlayer can only cut from a looping sound to the next one. Feed three
// short blocks to the Windows mixer so the purr can fade under a new voice.
// All device access stays off the desktop/input thread.
sealed class PetAudio
{
    const int Block = 384, Release = 1536; // 16 and 64 ms at 24 kHz
    readonly object gate = new object();
    bool running;
    internal sealed class Voices
    {
        short[] voice, tail;
        int pos, last, fade;
        bool repeating, wrap;
        internal bool Active { get { return voice != null || tail != null; } }
        internal void Set(short[] next, bool loop)
        {
            if (voice == next) return;
            if (voice != null)
            {
                tail = voice;
                last = pos;
                fade = Release;
                wrap = repeating;
            }
            voice = next;
            pos = 0;
            repeating = loop;
        }
        internal void Render(short[] samples)
        {
            for (int i=0; i<samples.Length; ++i)
            {
                int x = 0;
                if (voice != null)
                {
                    x = voice[pos++];
                    if (pos == voice.Length)
                    {
                        pos = 0;
                        if (!repeating) voice = null;
                    }
                }
                if (tail != null)
                {
                    x += tail[last++] * fade / Release;
                    if (--fade == 0 || (last == tail.Length && !wrap)) tail = null;
                    else if (last == tail.Length) last = 0;
                }
                samples[i] = (short)Math.Max(-32768,Math.Min(32767,x));
            }
        }
    }
    Voices voices = new Voices();
    internal void Set(short[] next,bool loop)
    {
        lock (gate)
        {
            voices.Set(next,loop);
            if (!running && voices.Active) running = ThreadPool.QueueUserWorkItem(Pump);
        }
    }
    void Pump(object unused)
    {
        bool success = false;
        try { success = StreamToDevice(); }
        finally
        {
            lock (gate)
            {
                // A new stroke may have arrived while the old device closed.
                // On device removal drop the obsolete voice and retry only on
                // the next explicit cue, without blocking the mouse.
                if (!success) voices = new Voices();
                running = voices.Active && ThreadPool.QueueUserWorkItem(Pump);
            }
        }
    }
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    struct WaveFormat
    {
        public ushort format,channels;
        public uint sampleRate,byteRate;
        public ushort align,bits,extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public IntPtr data;
        public uint length,recorded;
        public IntPtr user;
        public uint flags,loops;
        public IntPtr next,reserved;
    }
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr dev,uint id,ref WaveFormat fmt,IntPtr done,IntPtr user,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr dev,IntPtr header,int size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr dev,IntPtr header,int size);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr dev);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr dev,IntPtr header,int size);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr dev);
    bool StreamToDevice()
    {
        const uint Mapper = 0xffffffff, EventCallback = 0x50000;
        const int Done = 1;
        var fmt = new WaveFormat { format=1,channels=1,sampleRate=24000,byteRate=48000,align=2,bits=16 };
        int size = Marshal.SizeOf(typeof(Header)), flagOffset = Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
        var headers = new IntPtr[3];
        var samples = new short[Block];
        using (var signal = new AutoResetEvent(false))
        {
            IntPtr device;
            if (waveOutOpen(out device,Mapper,ref fmt,signal.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,EventCallback)!=0)
                return false;
            int prepared = 0;
            try
            {
                for (int i=0; i<headers.Length; i++)
                {
                    var ptr = headers[i] = Marshal.AllocHGlobal(size+2*Block);
                    Marshal.StructureToPtr(new Header {data=ptr+size,length=2*Block},ptr,false);
                    if (waveOutPrepareHeader(device,ptr,size)!=0) return false;
                    prepared++;
                }
                int first = 0, queued = 0;
                for (;;)
                {
                    while (queued > 0 && (Marshal.ReadInt32(headers[first],flagOffset)&Done)!=0)
                    {
                        first = (first+1)%headers.Length;
                        queued--;
                    }
                    while (queued < headers.Length)
                    {
                        lock (gate)
                        {
                            if (!voices.Active) break;
                            voices.Render(samples);
                        }
                        var h = headers[(first+queued)%headers.Length];
                        Marshal.Copy(samples,0,h+size,Block);
                        if (waveOutWrite(device,h,size)!=0) return false;
                        queued++;
                    }
                    if (queued==0) return true;
                    if (!signal.WaitOne(650)) return false;
                }
            }
            finally
            {
                waveOutReset(device);
                for (int i=0; i<prepared; ++i) waveOutUnprepareHeader(device,headers[i],size);
                waveOutClose(device);
                foreach (var h in headers) if (h!=IntPtr.Zero) Marshal.FreeHGlobal(h);
            }
        }
    }
}
#endif
