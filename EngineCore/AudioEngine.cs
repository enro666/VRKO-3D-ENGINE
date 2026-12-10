using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Silk.NET.OpenAL;

namespace VRKO_3D_ENGINE.EngineCore
{
    // OpenAL ile WAV calar. Cihaz ya da kutuphane yoksa uygulama sessiz calismaya devam eder.
    public sealed unsafe class AudioEngine
    {
        private readonly ConsoleLog _log;
        private AL _al;
        private ALContext _alc;
        private Device* _device;
        private Context* _context;
        private bool _ready;
        private readonly Dictionary<string, uint> _buffers = new Dictionary<string, uint>();
        private readonly Dictionary<SceneObject, uint> _sources = new Dictionary<SceneObject, uint>();
        private readonly HashSet<string> _reported = new HashSet<string>();

        public AudioEngine(ConsoleLog log) { _log = log; }

        public bool IsReady => _ready;

        public void Initialize()
        {
            try
            {
                _alc = ALContext.GetApi();
                _al = AL.GetApi();
                _device = _alc.OpenDevice("");
                if (_device == null)
                {
                    _log.Add("Ses cihazi bulunamadi; ses kapali.", ConsoleLevel.Error);
                    return;
                }
                _context = _alc.CreateContext(_device, (int*)null);
                _alc.MakeContextCurrent(_context);
                _ready = true;
            }
            catch (Exception ex)
            {
                _ready = false;
                _log.Add("Ses baslatilamadi (uygulama sessiz calisacak): " + ex.Message, ConsoleLevel.Error);
            }
        }

        // Nesnenin sesini bastan calar. Betikten: audio.Play(obj)
        public void Play(SceneObject obj)
        {
            if (!_ready || obj == null || string.IsNullOrEmpty(obj.SoundPath)) return;
            try
            {
                if (!File.Exists(obj.SoundPath))
                {
                    Report("Ses dosyasi bulunamadi: " + obj.SoundPath);
                    return;
                }

                uint buffer = GetBuffer(obj.SoundPath);
                if (!_sources.TryGetValue(obj, out uint source))
                {
                    source = _al.GenSource();
                    _sources[obj] = source;
                }

                _al.SourceStop(source);
                _al.SetSourceProperty(source, SourceInteger.Buffer, (int)buffer);
                _al.SetSourceProperty(source, SourceBoolean.Looping, obj.SoundLoop);
                _al.SetSourceProperty(source, SourceFloat.Gain, Math.Clamp(obj.SoundVolume, 0f, 1f));
                _al.SourcePlay(source);
            }
            catch (Exception ex)
            {
                Report("Ses calinamadi (" + Path.GetFileName(obj.SoundPath) + "): " + ex.Message);
            }
        }

        // Betikten: audio.Stop(obj)
        public void Stop(SceneObject obj)
        {
            if (!_ready || obj == null) return;
            if (_sources.TryGetValue(obj, out uint source)) _al.SourceStop(source);
        }

        public void SetVolume(SceneObject obj, float volume)
        {
            if (!_ready || obj == null) return;
            if (_sources.TryGetValue(obj, out uint source))
                _al.SetSourceProperty(source, SourceFloat.Gain, Math.Clamp(volume, 0f, 1f));
        }

        public void StopAll()
        {
            _reported.Clear();
            if (!_ready) return;
            foreach (var source in _sources.Values)
            {
                _al.SourceStop(source);
                _al.DeleteSource(source);
            }
            _sources.Clear();
        }

        private void Report(string message)
        {
            if (_reported.Add(message)) _log.Add(message, ConsoleLevel.Error);
        }

        private uint GetBuffer(string path)
        {
            if (_buffers.TryGetValue(path, out uint cached)) return cached;

            byte[] pcm = LoadWav(path, out BufferFormat format, out int rate);
            uint buffer = _al.GenBuffer();
            fixed (byte* data = pcm)
            {
                _al.BufferData(buffer, format, data, pcm.Length, rate);
            }
            _buffers[path] = buffer;
            return buffer;
        }

        // 8/16/24/32 bit PCM ve 32 bit float WAV; 1 ya da 2 kanal.
        private static byte[] LoadWav(string path, out BufferFormat format, out int rate)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 12 || Encoding.ASCII.GetString(file, 0, 4) != "RIFF" || Encoding.ASCII.GetString(file, 8, 4) != "WAVE")
                throw new InvalidDataException("Bu bir WAV dosyasi degil.");

            int pos = 12, channels = 0, bits = 0, tag = 0, dataStart = -1, dataLen = 0;
            rate = 0;

            while (pos + 8 <= file.Length)
            {
                string id = Encoding.ASCII.GetString(file, pos, 4);
                int size = BitConverter.ToInt32(file, pos + 4);
                int body = pos + 8;
                if (size < 0 || body + size > file.Length) size = file.Length - body;

                if (id == "fmt " && size >= 16)
                {
                    tag = BitConverter.ToUInt16(file, body);
                    channels = BitConverter.ToUInt16(file, body + 2);
                    rate = BitConverter.ToInt32(file, body + 4);
                    bits = BitConverter.ToUInt16(file, body + 14);
                    if (tag == 0xFFFE && size >= 26) tag = BitConverter.ToUInt16(file, body + 24);
                }
                else if (id == "data")
                {
                    dataStart = body;
                    dataLen = size;
                    break;
                }
                pos = body + size + (size & 1);
            }

            if (dataStart < 0 || channels < 1 || channels > 2 || rate <= 0)
                throw new InvalidDataException("WAV basligi okunamadi (1 ya da 2 kanal olmali).");

            int bytesPerSample = bits / 8;
            bool isInt = tag == 1 && (bits == 8 || bits == 16 || bits == 24 || bits == 32);
            bool isFloat = tag == 3 && bits == 32;
            if (!isInt && !isFloat)
                throw new InvalidDataException("Desteklenmeyen WAV bicimi; 8/16/24/32 bit PCM kullanin.");

            int frame = bytesPerSample * channels;
            dataLen -= dataLen % frame;
            int count = dataLen / bytesPerSample;
            byte[] pcm;

            if (tag == 1 && (bits == 8 || bits == 16))
            {
                pcm = new byte[dataLen];
                Buffer.BlockCopy(file, dataStart, pcm, 0, dataLen);
            }
            else
            {
                // 24/32 bit ve float: 16 bit'e cevir.
                pcm = new byte[count * 2];
                for (int i = 0; i < count; i++)
                {
                    int at = dataStart + i * bytesPerSample;
                    short s;
                    if (isFloat) s = (short)Math.Clamp(BitConverter.ToSingle(file, at) * 32767f, -32768f, 32767f);
                    else if (bits == 24) s = (short)(file[at + 1] | (file[at + 2] << 8));
                    else s = (short)(file[at + 2] | (file[at + 3] << 8));
                    pcm[i * 2] = (byte)(s & 0xFF);
                    pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
                }
            }

            bool eightBit = tag == 1 && bits == 8;
            format = channels == 1
                ? (eightBit ? BufferFormat.Mono8 : BufferFormat.Mono16)
                : (eightBit ? BufferFormat.Stereo8 : BufferFormat.Stereo16);
            return pcm;
        }
    }
}
