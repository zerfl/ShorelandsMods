using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lua;

namespace ShorelandsMods.Core.Areas
{
    internal enum ClipStatus
    {
        Loading,
        Ready,
        Failed,
    }

    // What the game does with sound (Game/Assets/AudioOut.cs; a fake offline). Volumes are 0..1 before the game's
    // master volume, which applies to everything.
    internal interface IAudioOut
    {
        int Load(string fullPath);
        ClipStatus Status(int clip, out string problem);
        void Unload(int clip);

        // A one-shot in a voice group of at most `voices`; when all are busy the one that started first stops.
        void Play(int clip, double volume, string group, int voices);

        int StartLoop(int clip, double volume, double fadeSeconds);
        void StopLoop(int loop, double fadeSeconds);

        // Stops the one-shots of a voice group at once; whether one of them still plays.
        void Stop(string group);
        bool IsPlaying(string group);

        // Stops a voice group and removes its voices (a mod's group, when the mod stops).
        void Drop(string group);

        // The game's master volume (0..1), which every sound follows.
        double MasterVolume { get; }
    }

    // A preview of a sound or cue: what plays, or Problem, why nothing does.
    internal sealed class PreviewPlay
    {
        public string Name,
            Rel,
            Problem;

        // How many files the sound's folder has; 0 for a single file.
        public int FolderFiles;

        // The file's length from its header; 0 when no sound plays.
        public double Seconds;

        public static PreviewPlay Not(string why) => new PreviewPlay { Problem = why };
    }

    // sounds/ (events by name, loops for the weather and zone music) and the Lua functions SoundPlay, SoundLoop,
    // SoundStop.
    internal sealed class SoundArea : Area
    {
        public const double Fade = 1.5;

        // The voice group of author previews (Mods page, /preview): one voice, a new preview stops the last.
        public const string PreviewGroup = "preview";

        sealed class PackFile
        {
            public string Rel;
            public int Clip;
        }

        // A mod's sound for one name: one file, or the files of its folder sounds/<name>/ (one plays at random, never
        // the same twice in a row). The name is the conflict unit.
        sealed class PackSound
        {
            public string ModId,
                Key,
                Folder;
            public readonly List<PackFile> Files = new List<PackFile>();
            public PackFile Last;
            public SoundOptions Options;

            public string Rel => Folder ?? Files[0].Rel;
        }

        sealed class Clip
        {
            public int Handle;
            public long Bytes;
            public double Seconds;
            public bool Told;
        }

        sealed class Pending
        {
            public Clip Clip;
            public double Volume,
                Asked;
            public string LoopId;
        }

        sealed class State
        {
            public readonly Dictionary<string, Clip> Clips = new Dictionary<string, Clip>(
                StringComparer.OrdinalIgnoreCase
            );
            public long Bytes;
            public readonly List<AssetLine> Ignored = new List<AssetLine>();
            public readonly List<Pending> Pending = new List<Pending>();
            public readonly Dictionary<string, int> Loops = new Dictionary<string, int>();
            public readonly Dictionary<string, Checked> Checked = new Dictionary<string, Checked>(
                StringComparer.OrdinalIgnoreCase
            );
            public long CheckedBytes;
        }

        struct Checked
        {
            public bool Ok;
            public double Seconds;
            public long Bytes;
            public string Problem;
        }

        // A loop the host plays for the pack (music, weather): which sound, which mod's file, which voice.
        sealed class PackLoop
        {
            public string Name;
            public PackSound Sound;
            public int Voice;
        }

        public readonly IAudioOut Audio;
        Overrides<PackSound> pack;
        readonly Dictionary<string, double> lastPlayed = new Dictionary<string, double>();
        readonly List<(int Clip, double At)> retired = new List<(int, double)>();
        PackLoop music,
            weatherLoop,
            fireflyLoop;
        string zone,
            weather;
        bool night,
            fireflies;

        // Picks among a sound's files; tests seed it.
        public Random Rng = new Random();

        public SoundArea(IAudioOut audio)
        {
            Audio = audio;
        }

        public override string Name => "Sound";

        protected internal override void Register(AreaSetup s)
        {
            s.Function(
                "SoundPlay( file:string, [volume:number] ) -> ok:boolean",
                "plays a sound file of this mod once: .ogg (Vorbis) or .wav inside the mod folder (\"files/x.ogg\"), "
                    + "at most "
                    + Limits.SoundSecondsOnce
                    + " s; volume 0 to 1 (default 1), times the game's master volume. The first play of a file may start a "
                    + "few frames late (one still loading after 1 s is dropped); "
                    + Limits.SoundVoicesPerMod
                    + " voices per mod, a new one stops the oldest. false (nothing played) for a file that is missing, "
                    + "outside the mod, too long or not playable; false when volume was clamped",
                Play
            );
            s.Function(
                "SoundLoop( id:string, file:string, [volume:number] ) -> ok:boolean",
                "plays a sound file of this mod over and over until SoundStop( id ) or the mod stops; the same id "
                    + "again replaces it. Files as SoundPlay, at most "
                    + Limits.SoundSecondsLoop
                    + " s. false (nothing played) as SoundPlay, for an id over 40 characters, or a loop beyond the "
                    + Limits.SoundLoopsPerMod
                    + " a mod may play",
                Loop
            );
            s.Function(
                "SoundStop( id:string )",
                "stops the loop started with that id (a short fade); an unknown id is ignored",
                Stop
            );
        }

        protected internal override void HostStarted() => pack = new Overrides<PackSound>(Host.OrderOf);

        // ---- the pack: sounds/ ----

        protected internal override void ModStarted(Mod mod)
        {
            var scan = AssetScan.Of(mod);
            var st = mod.Get<State>();
            var opts = new Dictionary<string, SoundOptions>();
            if (scan.SoundsXml != null)
            {
                var problems = new List<string>();
                opts = AssetXml.Sounds(
                    AssetXml.Read(scan.SoundsXml, problems),
                    problems,
                    Host.Area<MessageArea>()?.Table
                );
                foreach (var p in problems)
                    st.Ignored.Add(new AssetLine("sounds/sounds.xml", AssetState.Ignored, p));
            }
            var files = scan.OfKind(AssetKind.Sound).ToList();
            foreach (var name in opts.Keys)
                if (!files.Any(f => f.Key == name))
                    st.Ignored.Add(
                        new AssetLine(
                            "sounds/sounds.xml",
                            AssetState.Ignored,
                            "an entry for "
                                + name
                                + ", but the mod has no sounds/"
                                + name
                                + ".ogg or .wav (or folder sounds/"
                                + name
                                + "/)"
                        )
                    );
            // Each file of a folder is opened on its own, so each counts against the mod's limits.
            foreach (var g in files.GroupBy(f => f.Key))
            {
                var sound = new PackSound
                {
                    ModId = mod.Id,
                    Key = g.Key,
                    Folder = g.First().Folder,
                    Options = opts.TryGetValue(g.Key, out var o) ? o : new SoundOptions(),
                };
                foreach (var f in g)
                {
                    var clip = Open(
                        mod,
                        f.Full,
                        AssetNames.IsLoop(f.Key) ? Limits.SoundSecondsLoop : Limits.SoundSecondsOnce,
                        out string why
                    );
                    if (clip == null)
                        st.Ignored.Add(new AssetLine(f.Rel, AssetState.Ignored, why));
                    else
                        sound.Files.Add(new PackFile { Rel = f.Rel, Clip = clip.Handle });
                }
                if (sound.Files.Count > 0)
                    pack.Add(g.Key, mod.Id, sound);
            }
        }

        // A sound of the game happened ("wallet_gain", "ui_open", ...): the winning pack sound plays, if any.
        public void Event(string name)
        {
            if (pack == null)
                return;
            var s = pack.WinnerValue(name);
            if (s == null || !s.Files.Any(IsReady))
                return;
            double now = Host.Env.Now;
            if (lastPlayed.TryGetValue(name, out double at) && now - at < s.Options.Cooldown)
                return;
            lastPlayed[name] = now;
            Audio.Play(Pick(s).Clip, s.Options.Volume, "pack", Limits.SoundVoicesPack);
        }

        bool IsReady(PackFile f) => Audio.Status(f.Clip, out _) == ClipStatus.Ready;

        // One of the sound's loaded files at random, not the last one when there is another; null when none is loaded.
        PackFile Pick(PackSound s)
        {
            var ready = s.Files.Where(IsReady).ToList();
            if (ready.Count > 1)
                ready.Remove(s.Last);
            if (ready.Count == 0)
                return null;
            return s.Last = ready[Rng.Next(ready.Count)];
        }

        // A server or info line was shown: its own msg_<key> sound if any mod has one, else the one for its style.
        public void Message(string key, string style)
        {
            string own = MessageTable.SoundOf(key);
            Event(pack?.WinnerValue(own) != null ? own : MessageTable.StyleSound(style));
        }

        // Whether a mod's sounds/ has a file for the name, so an event can fall back to a more general one.
        public bool HasPackSound(string name) => pack?.WinnerValue(name) != null;

        // The general sound plays when no mod has a file for the specific one (menu_open for menu_open_shop).
        public void Event(string name, string fallback) => Event(HasPackSound(name) ? name : fallback);

        // Where the player is, for the music; null outside the world.
        public void SetZone(string z) => zone = z;

        public void SetNight(bool n) => night = n;

        // "clear", "rain" or "snow" (Weather), for the weather loop; null outside the world.
        public void SetWeather(string w) => weather = w;

        public void SetFireflies(bool f) => fireflies = f;

        protected internal override void Update(double now)
        {
            if (pack.Dirty.Count > 0)
            {
                foreach (var key in pack.TakeDirty())
                    if (pack.WinnerValue(key) is PackSound s)
                        RejectFailed(s);
            }
            foreach (var mod in Host.Mods)
                if (mod.Find<State>() is State st && st.Pending.Count > 0)
                    RunPending(mod, st, now);
            string m = AssetNames.Music(zone, night, n => Ready(pack.WinnerValue(n)));
            music = Follow(music, m);
            string loop = weather == Weather.Rain || weather == Weather.Snow ? weather + "_loop" : null;
            weatherLoop = Follow(weatherLoop, loop != null && zone != null ? loop : null);
            fireflyLoop = Follow(fireflyLoop, fireflies && zone != null ? "fireflies_loop" : null);
            for (int i = retired.Count - 1; i >= 0; i--)
                if (now >= retired[i].At)
                {
                    Audio.Unload(retired[i].Clip);
                    retired.RemoveAt(i);
                }
        }

        bool Ready(PackSound s)
        {
            if (s == null)
                return false;
            RejectFailed(s);
            return s.Files.Any(IsReady);
        }

        // A file the game cannot decode is reported and dropped; a sound without files leaves the next mod's to win.
        void RejectFailed(PackSound s)
        {
            for (int i = s.Files.Count - 1; i >= 0; i--)
            {
                var f = s.Files[i];
                if (Audio.Status(f.Clip, out string problem) != ClipStatus.Failed)
                    continue;
                s.Files.RemoveAt(i);
                var mod = Host.Find(s.ModId);
                if (mod?.Find<State>() is State st)
                {
                    st.Ignored.Add(new AssetLine(f.Rel, AssetState.Ignored, "it does not play: " + problem));
                    Host.Notice(mod, f.Rel + " does not play: " + problem + ".");
                }
            }
            if (s.Files.Count == 0)
                pack.Remove(s.Key, s.ModId);
        }

        // Keeps a pack loop on the wanted sound (and that sound's winning mod): crossfades on a change. A sound with
        // several files picks one each time its loop starts.
        PackLoop Follow(PackLoop current, string want)
        {
            var sound = want != null ? pack.WinnerValue(want) : null;
            if (!Ready(sound))
                sound = null;
            if (current != null && current.Name == want && current.Sound == sound)
                return current;
            if (current != null)
                Audio.StopLoop(current.Voice, Fade);
            if (sound == null)
                return null;
            return new PackLoop
            {
                Name = want,
                Sound = sound,
                Voice = Audio.StartLoop(Pick(sound).Clip, sound.Options.Volume, Fade),
            };
        }

        protected internal override void ModStopping(Mod mod)
        {
            pack.RemoveMod(mod.Id);
            Audio.Drop(GroupOf(mod));
            // A loop playing this mod's file fades out (or over to the next mod's); its clips stay loaded until then.
            music = Follow(music, music?.Name);
            weatherLoop = Follow(weatherLoop, weatherLoop?.Name);
            fireflyLoop = Follow(fireflyLoop, fireflyLoop?.Name);
            var st = mod.Find<State>();
            if (st == null)
                return;
            foreach (var c in st.Clips.Values)
                Retire(c.Handle);
        }

        static string GroupOf(Mod mod) => "mod:" + mod.Id;

        public void Retire(int clip) => retired.Add((clip, Host.Env.Now + Fade + 0.1));

        protected internal override void Shutdown()
        {
            if (music != null)
                Audio.StopLoop(music.Voice, 0);
            if (weatherLoop != null)
                Audio.StopLoop(weatherLoop.Voice, 0);
            if (fireflyLoop != null)
                Audio.StopLoop(fireflyLoop.Voice, 0);
            music = weatherLoop = fireflyLoop = null;
            foreach (var r in retired)
                Audio.Unload(r.Clip);
            retired.Clear();
        }

        protected internal override IEnumerable<AssetLine> AssetLines(Mod mod)
        {
            var lines = new List<AssetLine>();
            foreach (var key in pack.KeysOf(mod.Id))
            {
                var mine = pack.ValueOf(key, mod.Id);
                var win = pack.Winner(key);
                int n = mine.Files.Count;
                var line =
                    win.ModId != mod.Id ? new AssetLine(mine.Rel, AssetState.Overridden, win.ModId)
                    : mine.Files.Any(f => Audio.Status(f.Clip, out _) == ClipStatus.Loading)
                        ? new AssetLine(mine.Rel, AssetState.Waiting, "still loading")
                    : new AssetLine(
                        mine.Rel,
                        AssetState.Applied,
                        mine.Folder != null ? n + (n == 1 ? " file" : " files") + ", one at random each time" : null
                    );
                line.Files = n;
                lines.Add(line);
            }
            if (mod.Find<State>() is State st)
                lines.AddRange(st.Ignored);
            return lines;
        }

        // ---- previews (author tools; never reachable from Lua) ----

        public IEnumerable<string> PreviewNames(Mod mod) => pack.KeysOf(mod.Id);

        // Plays the mod's own file for a sound name once, even where another mod's file wins or no event is due; a
        // loop plays once too. A folder plays one of its files as its event would, or the file named (file: its path
        // in the mod, "sounds/chat/b.ogg").
        public PreviewPlay Preview(Mod mod, string name, string file = null)
        {
            var s = pack.ValueOf(name, mod.Id);
            if (s == null)
                return PreviewPlay.Not("it has no sounds/" + name + ".ogg or .wav");
            var f =
                file != null
                    ? s.Files.FirstOrDefault(x => string.Equals(x.Rel, file, StringComparison.OrdinalIgnoreCase))
                : s.Folder != null ? Pick(s) ?? s.Files[0]
                : s.Files[0];
            if (f == null)
                return PreviewPlay.Not("it does not use " + file);
            var played = PlayPreview(f.Clip, s.Options.Volume, f.Rel);
            played.Name = name;
            played.FolderFiles = s.Folder != null ? s.Files.Count : 0;
            return played;
        }

        // The sound name a file of one of the mod's sound folders plays for ("sounds/chat/b.ogg" -> chat), with its
        // path as the report gives it; null for anything else.
        public (string Name, string Rel) FolderFile(Mod mod, string path)
        {
            string p = path.Replace('\\', '/');
            if (!p.StartsWith("sounds/", StringComparison.OrdinalIgnoreCase))
                p = "sounds/" + p;
            foreach (var key in pack.KeysOf(mod.Id))
            {
                var s = pack.ValueOf(key, mod.Id);
                if (s.Folder == null)
                    continue;
                var f = s.Files.FirstOrDefault(x => string.Equals(x.Rel, p, StringComparison.OrdinalIgnoreCase));
                if (f != null)
                    return (key, f.Rel);
            }
            return (null, null);
        }

        public PreviewPlay PlayPreview(int clip, double volume, string rel)
        {
            switch (Audio.Status(clip, out string problem))
            {
                case ClipStatus.Loading:
                    return PreviewPlay.Not(rel + " is still loading; try again in a moment");
                case ClipStatus.Failed:
                    return PreviewPlay.Not(rel + " does not play: " + problem);
            }
            Audio.Play(clip, volume, PreviewGroup, 1);
            return new PreviewPlay { Rel = rel, Seconds = clipSeconds.TryGetValue(clip, out double s) ? s : 0 };
        }

        // Every sound follows the game's master volume; at 0 a preview is silent.
        public bool Muted => Audio.MasterVolume < 0.005;

        public const string MutedSentence =
            "The game's volume is at 0, so you hear nothing: turn it up under Settings, Audio.";

        public void StopPreview() => Audio.Stop(PreviewGroup);

        public bool PreviewPlaying => Audio.IsPlaying(PreviewGroup);

        // A clip of the mod (sounds/, cues/, SoundPlay), loaded once per mod start and unloaded when it stops;
        // -1 with a sentence if the file cannot be used. Counts against the mod's sound limits.
        public int OpenClip(Mod mod, string full, double maxSeconds, out string why) =>
            Open(mod, full, maxSeconds, out why)?.Handle ?? -1;

        readonly Dictionary<int, double> clipSeconds = new Dictionary<int, double>();

        Clip Open(Mod mod, string full, double maxSeconds, out string why)
        {
            var st = mod.Get<State>();
            if (st.Clips.TryGetValue(full, out var c))
                return Fits(c, maxSeconds, out why) ? c : null;
            // Read once per mod start, refused or not; all files read for a mod together at most twice what it may load.
            if (!st.Checked.TryGetValue(full, out var file))
            {
                var info = new FileInfo(full);
                long length = info.Exists ? info.Length : 0;
                if (length <= Limits.SoundFileBytes && st.CheckedBytes + length > 2 * Limits.SoundBytesPerMod)
                {
                    why = "the host already read " + Mb(2 * Limits.SoundBytesPerMod) + " of the mod's sound files";
                    return null;
                }
                if (length <= Limits.SoundFileBytes)
                    st.CheckedBytes += length;
                file.Ok = FileHeaders.Audio(full, out file.Seconds, out file.Problem);
                file.Bytes = length;
                st.Checked[full] = file;
            }
            why = file.Problem;
            if (!file.Ok)
                return null;
            if (st.Clips.Count >= Limits.SoundClipsPerMod)
            {
                why = "the mod already has " + Limits.SoundClipsPerMod + " sound files loaded";
                return null;
            }
            if (st.Bytes + file.Bytes > Limits.SoundBytesPerMod)
            {
                why = "the mod's sounds would be over " + Mb(Limits.SoundBytesPerMod) + " together";
                return null;
            }
            c = new Clip { Seconds = file.Seconds, Bytes = file.Bytes };
            if (!Fits(c, maxSeconds, out why))
                return null;
            c.Handle = Audio.Load(full);
            clipSeconds[c.Handle] = file.Seconds;
            st.Clips[full] = c;
            st.Bytes += file.Bytes;
            return c;
        }

        static bool Fits(Clip c, double max, out string why)
        {
            why =
                c.Seconds > max
                    ? "it is " + LuaText.Num(Math.Round(c.Seconds, 1)) + " s long; it may be at most " + max + " s"
                    : null;
            return why == null;
        }

        static string Mb(long bytes) => LuaText.Num(Math.Round(bytes / 1048576.0, 1)) + " MB";

        // ---- Lua ----

        // Null (refused) for a file that cannot be played.
        Clip LuaClip(ApiCall c, int arg, double maxSeconds)
        {
            string path = c.String(arg, "file");
            string full = ModPaths.ResolveFile(
                c.Mod.Dir,
                c.Mod.Id,
                path,
                ModPaths.SoundExtensions,
                out var rel,
                out var error
            );
            if (full == null)
                c.Refuse(arg, error);
            else if (!File.Exists(full))
                c.Refuse(arg, "there is no file " + rel + " in the mod folder");
            else if (Open(c.Mod, full, maxSeconds, out string why) is Clip clip)
                return clip;
            else
                c.Refuse(arg, rel + " cannot be played: " + why);
            return null;
        }

        int Play(ApiCall c)
        {
            var clip = LuaClip(c, 1, Limits.SoundSecondsOnce);
            double volume = c.OptClamp(2, "volume", 1, 0, 1);
            if (clip == null)
                return c.ReturnOk();
            c.Mod.Get<State>()
                .Pending.Add(
                    new Pending
                    {
                        Clip = clip,
                        Volume = volume,
                        Asked = Host.Env.Now,
                    }
                );
            RunPending(c.Mod, c.Mod.Get<State>(), Host.Env.Now);
            return c.ReturnOk();
        }

        int Loop(ApiCall c)
        {
            string id = c.String(1, "id");
            if (id.Length == 0 || id.Length > 40)
            {
                c.Refuse(
                    1,
                    "a loop id must be 1 to 40 characters, so the loop \""
                        + TextEscape.Clip(id, 40)
                        + "\" was not started"
                );
                return c.ReturnOk();
            }
            var clip = LuaClip(c, 2, Limits.SoundSecondsLoop);
            double volume = c.OptClamp(3, "volume", 1, 0, 1);
            if (clip == null)
                return c.ReturnOk();
            var mod = c.Mod;
            var st = mod.Get<State>();
            if (
                !st.Loops.ContainsKey(id)
                && st.Pending.All(p => p.LoopId != id)
                && LoopCount(st) >= Limits.SoundLoopsPerMod
            )
            {
                c.Refuse(
                    0,
                    "the mod already plays "
                        + Limits.SoundLoopsPerMod
                        + " loops, so \""
                        + TextEscape.Clip(id, 40)
                        + "\" was not started"
                );
                return c.ReturnOk();
            }
            var pending = new Pending
            {
                Clip = clip,
                Volume = volume,
                Asked = Host.Env.Now,
                LoopId = id,
            };
            mod.Resources.Add("sound_loop", id, () =>
            {
                st.Pending.Remove(pending);
                if (st.Loops.TryGetValue(id, out int voice))
                {
                    st.Loops.Remove(id);
                    Audio.StopLoop(voice, 0.1);
                }
            });
            st.Pending.Add(pending);
            RunPending(mod, st, Host.Env.Now);
            return c.ReturnOk();
        }

        static int LoopCount(State st) => st.Loops.Count + st.Pending.Count(p => p.LoopId != null);

        int Stop(ApiCall c)
        {
            c.Mod.Resources.Remove("sound_loop", c.String(1, "id"));
            return c.Return();
        }

        // Plays what waited for its clip to load; a one-shot that waited too long is dropped.
        void RunPending(Mod mod, State st, double now)
        {
            for (int i = 0; i < st.Pending.Count; i++)
            {
                var p = st.Pending[i];
                var status = Audio.Status(p.Clip.Handle, out string problem);
                if (status == ClipStatus.Loading && (p.LoopId != null || now - p.Asked < Limits.SoundLateSeconds))
                    continue;
                st.Pending.RemoveAt(i--);
                if (status == ClipStatus.Failed)
                {
                    if (!p.Clip.Told)
                        Host.Notice(mod, "a sound file does not play: " + problem + ".");
                    p.Clip.Told = true;
                    if (p.LoopId != null)
                        mod.Resources.Forget("sound_loop", p.LoopId);
                }
                else if (status == ClipStatus.Ready)
                {
                    if (p.LoopId == null)
                        Audio.Play(p.Clip.Handle, p.Volume, GroupOf(mod), Limits.SoundVoicesPerMod);
                    else
                        st.Loops[p.LoopId] = Audio.StartLoop(p.Clip.Handle, p.Volume, 0.1);
                }
            }
        }
    }
}
