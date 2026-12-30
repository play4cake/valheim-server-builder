// EN: P4C Builder - a server-side Valheim plugin (BepInEx) that places prepared buildings into a running world.
//   It levels and paints the ground under them and clears trees and rocks; every build can be undone from its journal.
//
//   How it works. Without a command the plugin does NOTHING (it only looks into the inbox folder every 2 s) and it does
//   not patch the game. A command is a file
//     BepInEx/config/p4c-builder/inbox/<name>.cmd   (key=value lines, # starts a comment)
//   The plugin moves it to done/, runs it and writes the progress to done/<name>.result.txt and to the BepInEx log
//   (lines starting with P4C-BUILD). To stop the current job, create an empty file inbox/cancel.
//
//   Operations (op=...):
//     signs   - list the signs in the world (text, position) - to find the one you need
//     probe   - survey a site without changing anything: ground height against the sign, water, what stands there
//     dump    - exact piece sizes from the game itself: colliders and snap points -> out/<name>.dump.tsv
//     build   - checks -> journal -> clearing -> levelling and painting the ground -> pieces, a few per second
//     undo    - roll a build back from its journal: remove the placed pieces, restore the ground
//               (cleared trees and rocks are not brought back)
//
//   The site is given by a sign: sign=<text on the sign> (yard centre = sign position, plan rotation = sign rotation + turn)
//   or by a point at=x,y,z,yaw. Yard height = sign height + yoffset.
//
//   Why it is done this way (game code of Valheim 1.0.32):
//    - NOT through loaded zones: a dedicated server keeps zones loaded only around 1e6,0,1e6 (Game.FixedUpdate), and mods
//      such as Dedicated Simulation load them only around players. So everything works on world records (ZDO)
//      directly - it works with nobody online, too;
//    - terrain: the original ground of a zone = HeightmapBuilder.RequestTerrainSync (the same generator that builds the
//      zone), changes = ZDO _TerrainCompiler with TCData bytes (TerrainComp.Save/Load format v2: 65x65 vertices of
//      levelDelta/smoothDelta plus paint). The game limits changes to +-8 m from the original ground, and so do we.
//      Players get it through ZDO sync; where the zone is already open, TerrainComp.CheckLoad re-reads it by DataRevision;
//    - a piece = a new ZDO of the prefab with the same flags ZNetView.Awake sets (Persistent/Type/Distant/Prefab/Rotation);
//      its owner (creator) is whoever placed the sign, as if they had built it with a hammer; the tag p4c_build=<id> is
//      used by undo. The object itself is created by the game of a player who comes near, and that game also computes
//      structural support (WearNTear): a piece without support falls down in front of that player.
// RU: P4C Builder - серверный плагин Valheim (BepInEx), который ставит готовые постройки в работающий мир.
//   Он выравнивает и красит под ними землю, убирает деревья и камни; любую постройку можно отменить по её журналу.
//
//   Как это работает. Без команды плагин НИЧЕГО не делает (только заглядывает в папку inbox каждые 2 с) и игру
//   не изменяет. Команда - это файл
//     BepInEx/config/p4c-builder/inbox/<name>.cmd   (строки key=value, с # начинается комментарий)
//   Плагин переносит его в done/, выполняет и пишет ход работы в done/<name>.result.txt и в журнал BepInEx
//   (строки начинаются с P4C-BUILD). Чтобы остановить текущее задание, создайте пустой файл inbox/cancel.
//
//   Операции (op=...):
//     signs   - перечислить таблички мира (текст, координаты), чтобы найти нужную
//     probe   - осмотреть площадку, ничего не меняя: высота земли относительно таблички, вода, что там стоит
//     dump    - точные размеры деталей из самой игры: коллайдеры и точки привязки -> out/<name>.dump.tsv
//     build   - проверки -> журнал -> расчистка -> выравнивание и покраска земли -> детали, по несколько в секунду
//     undo    - откатить постройку по журналу: убрать поставленные детали, вернуть землю
//               (убранные деревья и камни не возвращаются)
//
//   Площадку задаёт табличка: sign=<текст таблички> (центр двора = место таблички, поворот плана = поворот таблички + turn)
//   или точка at=x,y,z,yaw. Высота двора = высота таблички + yoffset.
//
//   Почему сделано так (код игры Valheim 1.0.32):
//    - НЕ через загруженные зоны: выделенный сервер держит загруженными только зоны вокруг 1e6,0,1e6 (Game.FixedUpdate), а моды
//      вроде Dedicated Simulation загружают их только вокруг игроков. Поэтому вся работа идёт прямо с записями мира (ZDO)
//      и не требует, чтобы кто-то был в игре;
//    - рельеф: исходная земля зоны = HeightmapBuilder.RequestTerrainSync (тот же генератор, что строит
//      зону), изменения = ZDO _TerrainCompiler с байтами TCData (формат TerrainComp.Save/Load v2: 65x65 вершин
//      levelDelta/smoothDelta плюс краска). Игра ограничивает изменения +-8 м от исходной земли, плагин тоже.
//      Игроки получают их через синхронизацию ZDO; где зона уже открыта, TerrainComp.CheckLoad перечитывает их по DataRevision;
//    - деталь = новый ZDO префаба с теми же флагами, что ставит ZNetView.Awake (Persistent/Type/Distant/Prefab/Rotation);
//      её владелец (creator) - тот, кто поставил табличку, как будто он построил её молотком; метка p4c_build=<id>
//      нужна для undo. Сам объект создаёт игра того игрока, который подошёл близко, и она же считает
//      опору (WearNTear): деталь без опоры падает на глазах у этого игрока.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace P4CBuilder
{
    [BepInPlugin(Guid, PluginName, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "play4cake.valheim.builder";
        public const string PluginName = "P4C Builder";
        public const string Version = "0.1.1";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly int TagHash = "p4c_build".GetStableHashCode();
        static readonly int SignHash = "sign".GetStableHashCode();

        static readonly FieldInfo FObjectsByID = AccessTools.Field(typeof(ZDOMan), "m_objectsByID");

        internal static ManualLogSource Log;
        string _inbox, _done, _journal, _plans, _out;
        float _nextPoll;
        bool _busy, _cancel;

        void Awake()
        {
            Log = Logger;
            string root = Path.Combine(Paths.ConfigPath, "p4c-builder");
            _inbox = Path.Combine(root, "inbox");
            _done = Path.Combine(root, "done");
            _journal = Path.Combine(root, "journal");
            _plans = Path.Combine(root, "plans");
            _out = Path.Combine(root, "out");
            foreach (string d in new[] { _inbox, _done, _journal, _plans, _out }) Directory.CreateDirectory(d);
            Logger.LogInfo("P4C-BUILD start version=" + Version + " dir=" + root + (FObjectsByID == null ? " MISSING: ZDOMan.m_objectsByID" : ""));
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextPoll) return;
            _nextPoll = now + 2f;
            try
            {
                string cancel = Path.Combine(_inbox, "cancel");
                if (File.Exists(cancel)) { File.Delete(cancel); if (_busy) { _cancel = true; Logger.LogInfo("P4C-BUILD cancel requested"); } }
                if (_busy) return;
                if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null || ZDOMan.instance == null || ZoneSystem.instance == null) return;
                string[] files = Directory.GetFiles(_inbox, "*.cmd");
                if (files.Length == 0) return;
                Array.Sort(files, StringComparer.Ordinal);
                string name = Path.GetFileNameWithoutExtension(files[0]);
                string dst = Path.Combine(_done, name + ".cmd");
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(files[0], dst);
                var cmd = ParseCmd(File.ReadAllLines(dst));
                var res = new Result(Path.Combine(_done, name + ".result.txt"), Logger);
                _busy = true;
                _cancel = false;
                StartCoroutine(RunJob(name, cmd, res));
            }
            catch (Exception e) { Logger.LogWarning("P4C-BUILD poll error: " + e.GetType().Name + ": " + e.Message); }
        }

        // ---------------------------------------------------------------------------------------- plumbing · служебное
        sealed class Result
        {
            readonly StreamWriter _w;
            readonly ManualLogSource _log;
            public Result(string path, ManualLogSource log)
            {
                _w = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = true };
                _log = log;
            }
            public void Line(string s) { _w.WriteLine(s); _log.LogInfo("P4C-BUILD " + s); }
            public void Close() { _w.Dispose(); }
        }

        static Dictionary<string, string> ParseCmd(string[] lines)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in lines)
            {
                string s = raw.Trim();
                if (s.Length == 0 || s[0] == '#') continue;
                int i = s.IndexOf('=');
                if (i <= 0) continue;
                d[s.Substring(0, i).Trim()] = s.Substring(i + 1).Trim();
            }
            return d;
        }

        static string Get(Dictionary<string, string> c, string k, string def) => c.TryGetValue(k, out string v) && v.Length > 0 ? v : def;
        // EN: Numbers from a command: finite and within [min, max], otherwise the job stops with an error before any change
        // RU: Числа из команды: конечные и в пределах [min, max], иначе задание останавливается с ошибкой до любых изменений
        static float GetF(Dictionary<string, string> c, string k, float def, float min, float max) => Num(k, Get(c, k, def.ToString(Inv)), min, max);
        static float Num(string what, string s, float min, float max)
        {
            float v = float.Parse(s, NumberStyles.Float, Inv);
            if (float.IsNaN(v) || float.IsInfinity(v) || v < min || v > max)
                throw new ArgumentException(what + "=" + s + " is out of range " + F(min) + ".." + F(max));
            return v;
        }
        // EN: Sign texts come from players: no control characters (no fake lines in results and logs), at most 100 characters
        // RU: Тексты табличек пишут игроки: убираем управляющие символы (без поддельных строк в результатах и журналах), не больше 100 символов
        static string Clean(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(Math.Min(s.Length, 100));
            foreach (char ch in s)
            {
                if (sb.Length >= 100) break;
                sb.Append(char.IsControl(ch) ? ' ' : ch);
            }
            return sb.ToString();
        }
        static bool GetB(Dictionary<string, string> c, string k, bool def) => Get(c, k, def ? "1" : "0") == "1";
        static string F(float v) => v.ToString("0.###", Inv);
        static string F(Vector3 v) => F(v.x) + "," + F(v.y) + "," + F(v.z);
        static string Id(ZDOID z) => z.UserID.ToString(Inv) + ":" + z.ID.ToString(Inv);
        static ZDOID ParseId(string s)
        {
            int i = s.IndexOf(':');
            return new ZDOID(long.Parse(s.Substring(0, i), Inv), uint.Parse(s.Substring(i + 1), Inv));
        }
        // EN: Plain file names only: letters, digits, dot, dash, underscore (no paths, no "C:", no streams, no "..")
        // RU: Только простые имена файлов: буквы, цифры, точка, дефис, подчёркивание (без путей, "C:", потоков и "..")
        static bool SafeName(string s) => s.Length > 0 && s.Length <= 100 && char.IsLetterOrDigit(s[0]) && !s.Contains("..")
            && s.All(ch => ch < 128 && (char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' || ch == '_'));
        static void Inc(Dictionary<string, int> d, string k) { d.TryGetValue(k, out int n); d[k] = n + 1; }
        static string Kinds(Dictionary<string, int> d) =>
            string.Join(" ", d.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + "=" + kv.Value.ToString(Inv)));

        IEnumerator RunJob(string name, Dictionary<string, string> c, Result r)
        {
            string op = Get(c, "op", "");
            r.Line("job=" + name + " op=" + op + " started=" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv));
            IEnumerator inner = null;
            try
            {
                switch (op)
                {
                    case "signs": inner = OpSigns(r); break;
                    case "probe": inner = OpProbe(name, c, r); break;
                    case "dump": inner = OpDump(name, c, r); break;
                    case "build": inner = OpBuild(c, r); break;
                    case "undo": inner = OpUndo(c, r); break;
                    default: r.Line("error=unknown operation op=" + op); break;
                }
            }
            catch (Exception e) { r.Line("error=" + e.GetType().Name + ": " + e.Message); }
            while (inner != null)
            {
                object cur;
                try
                {
                    if (!inner.MoveNext()) break;
                    cur = inner.Current;
                }
                catch (Exception e)
                {
                    r.Line("error=" + e.GetType().Name + ": " + e.Message);
                    Logger.LogError(e.ToString());
                    break;
                }
                yield return cur;
            }
            r.Line("finished=" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv));
            r.Close();
            _busy = false;
            _cancel = false;
        }

        static Dictionary<ZDOID, ZDO> AllZdos() => (Dictionary<ZDOID, ZDO>)FObjectsByID.GetValue(ZDOMan.instance);

        static string PrefabName(ZDO z)
        {
            GameObject p = ZNetScene.instance.GetPrefab(z.GetPrefab());
            return p != null ? p.name : "#" + z.GetPrefab().ToString(Inv);
        }

        static void Claim(ZDO z)
        {
            if (!z.IsOwner()) z.SetOwner(ZDOMan.GetSessionID());
        }

        static void DestroyZdo(ZDO z)
        {
            Claim(z);
            ZNetView v = ZNetScene.instance.FindInstance(z);
            if (v != null) ZNetScene.instance.Destroy(v.gameObject);
            else ZDOMan.instance.DestroyZDO(z);
        }

        // EN: A new world object, the same way ZNetView.Awake creates it for a freshly placed prefab
        // RU: Новый объект мира, созданный так же, как ZNetView.Awake создаёт его для только что поставленного префаба
        static ZDO NewZdo(GameObject prefab, Vector3 pos, Quaternion rot)
        {
            ZNetView nv = prefab.GetComponent<ZNetView>();
            int hash = prefab.name.GetStableHashCode();
            ZDO z = ZDOMan.instance.CreateNewZDO(pos, hash);
            z.Persistent = nv.m_persistent;
            z.Type = nv.m_type;
            z.Distant = nv.m_distant;
            z.SetPrefab(hash);
            z.SetRotation(rot);
            if (nv.m_syncInitialScale) z.Set(ZDOVars.s_scaleHash, prefab.transform.localScale);
            return z;
        }

        // --------------------------------------------------------------------------------------- site · площадка
        sealed class Frame
        {
            public Vector3 Pos;
            public float Yaw;
            public Quaternion Q, Inv;
            public ZDO Sign;
            public long Creator;
            public int CreatorIndex = -1;
            public Frame(Vector3 pos, float yaw)
            {
                Pos = pos;
                Yaw = Mathf.Repeat(yaw, 360f);
                Q = Quaternion.Euler(0f, Yaw, 0f);
                Inv = Quaternion.Inverse(Q);
            }
            public Vector3 ToLocal(Vector3 w) => Inv * (w - Pos);
            public Vector3 ToWorld(Vector3 l) => Pos + Q * l;
        }

        static List<ZDO> FindSigns(string needle)
        {
            var list = new List<ZDO>();
            foreach (ZDO z in AllZdos().Values)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != SignHash) continue;
                string t = z.GetString(ZDOVars.s_text);
                if (needle == null || (t != null && t.Trim().IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)) list.Add(z);
            }
            return list;
        }

        // EN: Site centre and rotation: from a sign (sign=text, turn=added rotation) or explicit (at=x,y,z,yaw)
        // RU: Центр и поворот площадки: по табличке (sign=текст, turn=добавочный поворот) или явно (at=x,y,z,yaw)
        static Frame ResolveFrame(Dictionary<string, string> c, Result r)
        {
            float yoff = GetF(c, "yoffset", 0f, -100f, 100f);
            string at = Get(c, "at", "");
            if (at.Length > 0)
            {
                string[] a = at.Split(',');
                if (a.Length != 4) { r.Line("error=at must be x,y,z,yaw"); return null; }
                var f = new Frame(new Vector3(Num("at.x", a[0], -12000f, 12000f), Num("at.y", a[1], -1000f, 1000f) + yoff,
                    Num("at.z", a[2], -12000f, 12000f)), Num("at.yaw", a[3], -3600f, 3600f));
                r.Line("origin=" + F(f.Pos) + " yaw=" + F(f.Yaw) + " from=at");
                return f;
            }
            string needle = Get(c, "sign", "");
            if (needle.Length == 0) { r.Line("error=need sign=<sign text> or at=x,y,z,yaw"); return null; }
            List<ZDO> signs = FindSigns(needle);
            if (signs.Count != 1)
            {
                r.Line("error=signs with the text \"" + needle + "\": " + signs.Count + " (exactly one is needed)");
                foreach (ZDO s in signs) r.Line("sign_found pos=" + F(s.GetPosition()) + " text=" + Clean(s.GetString(ZDOVars.s_text)));
                return null;
            }
            ZDO sg = signs[0];
            float signYaw = sg.GetRotation().eulerAngles.y;
            var fr = new Frame(sg.GetPosition() + Vector3.up * yoff, signYaw + GetF(c, "turn", 180f, -3600f, 3600f));
            fr.Sign = sg;
            fr.Creator = sg.GetLong(ZDOVars.s_creator);
            fr.CreatorIndex = sg.GetInt(ZDOVars.s_creatorIndex, -1);
            r.Line("origin=" + F(fr.Pos) + " yaw=" + F(fr.Yaw) + " sign_yaw=" + F(signYaw) + " sign_creator_set=" + (fr.Creator != 0 ? "1" : "0") + " from=sign");
            return fr;
        }

        // EN: Objects on the site from the world records (rectangle in plan coordinates + pad)
        // RU: Объекты на площадке по записям мира (прямоугольник в координатах плана + запас pad)
        sealed class Scan
        {
            public readonly List<ZDO> Clear = new List<ZDO>();
            public readonly Dictionary<string, int> ClearKinds = new Dictionary<string, int>();
            public readonly List<string> PlayerPieces = new List<string>();
            public readonly Dictionary<string, int> Other = new Dictionary<string, int>();
            public int Ruins, Creatures, Items, Ours;
        }

        static readonly Dictionary<int, int> KindCache = new Dictionary<int, int>();
        const int KPiece = 1, KChar = 2, KItem = 3, KVeg = 4, KOther = 5, KUnknown = 6;

        static int Kind(int prefabHash)
        {
            if (KindCache.TryGetValue(prefabHash, out int k)) return k;
            GameObject go = ZNetScene.instance.GetPrefab(prefabHash);
            if (go == null) k = KUnknown;
            else if (go.GetComponent<Piece>() != null) k = KPiece;
            else if (go.GetComponent<Character>() != null) k = KChar;
            else if (go.GetComponent<ItemDrop>() != null) k = KItem;
            else if (go.GetComponent<TreeBase>() != null || go.GetComponent<TreeLog>() != null || go.GetComponent<Destructible>() != null
                     || go.GetComponent<MineRock>() != null || go.GetComponent<MineRock5>() != null || go.GetComponent<Pickable>() != null) k = KVeg;
            else k = KOther;
            KindCache[prefabHash] = k;
            return k;
        }

        static Scan ScanArea(Frame fr, float hx, float hz, float pad, float ylo, float yhi)
        {
            var s = new Scan();
            foreach (ZDO z in AllZdos().Values)
            {
                if (z == null || !z.IsValid()) continue;
                Vector3 p = z.GetPosition();
                Vector3 l = fr.ToLocal(p);
                if (Mathf.Abs(l.x) > hx + pad || Mathf.Abs(l.z) > hz + pad || l.y < ylo || l.y > yhi) continue;
                if (fr.Sign != null && z == fr.Sign) continue;
                if (z.GetString(TagHash).Length > 0) { s.Ours++; continue; }
                switch (Kind(z.GetPrefab()))
                {
                    case KPiece:
                        if (z.GetLong(ZDOVars.s_creator) != 0) s.PlayerPieces.Add(PrefabName(z) + "@" + F(l));
                        else s.Ruins++;
                        break;
                    case KChar: s.Creatures++; break;
                    case KItem: s.Items++; break;
                    case KVeg: s.Clear.Add(z); Inc(s.ClearKinds, PrefabName(z)); break;
                    // EN: service objects (_ZoneCtrl, _TerrainCompiler) and items of client-side mods
                    // RU: служебные объекты (_ZoneCtrl, _TerrainCompiler) и предметы клиентских модов
                    case KUnknown: break;
                    default: Inc(s.Other, PrefabName(z)); break;
                }
            }
            return s;
        }

        static bool NoBuild(Frame fr, float hx, float hz)
        {
            for (float x = -hx; x <= hx + 0.1f; x += 4f)
                for (float z = -hz; z <= hz + 0.1f; z += 4f)
                    if (Location.IsInsideNoBuildLocation(fr.ToWorld(new Vector3(x, 0f, z)))) return true;
            return false;
        }

        // -------------------------------------------------------------------------------------- terrain · рельеф
        // EN: One 64x64 zone: original ground + changes from TCData (TerrainComp.Save format v2)
        // RU: Одна зона 64x64: исходная земля + изменения из TCData (формат TerrainComp.Save v2)
        sealed class ZoneTerrain
        {
            public Vector2s Id;
            public Vector3 Center;
            public int W;
            public float S;
            public float[] Base;
            public ZDO Tc;
            public int TcCount;
            public byte[] Before;
            public int Ops;
            public Vector3 LastOp;
            public float LastRadius;
            public bool[] ModH, ModP;
            public float[] Level, Smooth;
            public Color[] Paint;
            public double Snow;
            public bool Bad;

            public int Pitch => W + 1;
            public Vector3 Vertex(int x, int y) => new Vector3(Center.x + (x - W / 2) * S, 0f, Center.z + (y - W / 2) * S);
            public float Current(int i)
            {
                float h = Base[i] + (ModH[i] ? Level[i] + Smooth[i] : 0f);
                return Mathf.Clamp(h, Base[i] - 8f, Base[i] + 8f);
            }

            public void Load()
            {
                int n = Pitch * Pitch;
                ModH = new bool[n]; ModP = new bool[n]; Level = new float[n]; Smooth = new float[n]; Paint = new Color[n];
                if (Before == null) return;
                var p = new ZPackage(Utils.Decompress(Before));
                int ver = p.ReadInt();
                Ops = p.ReadInt();
                LastOp = p.ReadVector3();
                LastRadius = p.ReadSingle();
                int nh = p.ReadInt();
                if (nh != n) { Bad = true; return; }
                for (int i = 0; i < nh; i++)
                {
                    ModH[i] = p.ReadBool();
                    if (ModH[i]) { Level[i] = p.ReadSingle(); Smooth[i] = p.ReadSingle(); }
                }
                int np = p.ReadInt();
                // EN: old paint format (W*W) - such a zone is left alone
                // RU: старый формат краски (W*W) - такую зону не трогаем
                if (np != n) { Bad = true; return; }
                for (int i = 0; i < np; i++)
                {
                    ModP[i] = p.ReadBool();
                    if (ModP[i]) Paint[i] = new Color(p.ReadSingle(), p.ReadSingle(), p.ReadSingle(), p.ReadSingle());
                }
                if (ver >= 2) Snow = p.ReadDouble();
            }

            public byte[] Save()
            {
                var p = new ZPackage();
                p.Write(2);
                p.Write(Ops);
                p.Write(LastOp);
                p.Write(LastRadius);
                p.Write(ModH.Length);
                for (int i = 0; i < ModH.Length; i++)
                {
                    p.Write(ModH[i]);
                    if (ModH[i]) { p.Write(Level[i]); p.Write(Smooth[i]); }
                }
                p.Write(ModP.Length);
                for (int i = 0; i < ModP.Length; i++)
                {
                    p.Write(ModP[i]);
                    if (ModP[i]) { p.Write(Paint[i].r); p.Write(Paint[i].g); p.Write(Paint[i].b); p.Write(Paint[i].a); }
                }
                p.Write(Snow);
                return Utils.Compress(p.GetArray());
            }
        }

        static GameObject TcPrefab() => ZoneSystem.instance.m_zonePrefab.GetComponentInChildren<Heightmap>().m_terrainCompilerPrefab;

        // EN: All zones touched by the site rectangle + slope
        // RU: Все зоны, которые задевает прямоугольник площадки вместе с откосом
        static List<ZoneTerrain> Zones(Frame fr, float hx, float hz, float margin)
        {
            Heightmap hmPrefab = ZoneSystem.instance.m_zonePrefab.GetComponentInChildren<Heightmap>();
            int tcHash = TcPrefab().name.GetStableHashCode();
            float ex = hx + margin + 2f, ez = hz + margin + 2f;
            float minx = float.MaxValue, maxx = float.MinValue, minz = float.MaxValue, maxz = float.MinValue;
            foreach (var c in new[] { new Vector3(-ex, 0, -ez), new Vector3(ex, 0, -ez), new Vector3(-ex, 0, ez), new Vector3(ex, 0, ez) })
            {
                Vector3 w = fr.ToWorld(c);
                minx = Mathf.Min(minx, w.x); maxx = Mathf.Max(maxx, w.x); minz = Mathf.Min(minz, w.z); maxz = Mathf.Max(maxz, w.z);
            }
            Vector2s a = ZoneSystem.GetZone(new Vector3(minx, 0, minz)), b = ZoneSystem.GetZone(new Vector3(maxx, 0, maxz));
            var byZone = new Dictionary<Vector2s, ZoneTerrain>();
            for (int zy = a.y; zy <= b.y; zy++)
                for (int zx = a.x; zx <= b.x; zx++)
                {
                    var id = new Vector2s(zx, zy);
                    Vector3 center = ZoneSystem.GetZonePos(id);
                    var bd = HeightmapBuilder.instance.RequestTerrainSync(center, hmPrefab.m_width, hmPrefab.m_scale, false, WorldGenerator.instance);
                    var zt = new ZoneTerrain { Id = id, Center = center, W = hmPrefab.m_width, S = hmPrefab.m_scale };
                    zt.Base = bd.m_baseHeights.Select(h => h + center.y).ToArray();
                    byZone[id] = zt;
                }
            foreach (ZDO z in AllZdos().Values)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != tcHash) continue;
                if (!byZone.TryGetValue(ZoneSystem.GetZone(z.GetPosition()), out ZoneTerrain zt)) continue;
                zt.TcCount++;
                if (zt.Tc == null) { zt.Tc = z; zt.Before = z.GetByteArray(ZDOVars.s_TCData); }
            }
            foreach (ZoneTerrain zt in byZone.Values) zt.Load();
            return byZone.Values.ToList();
        }

        // EN: 0 inside the rectangle, outside - the distance to it
        // RU: Внутри прямоугольника 0, снаружи - расстояние до него
        static float OutDist(Vector3 l, float hx, float hz)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(l.x) - hx), dz = Mathf.Max(0f, Mathf.Abs(l.z) - hz);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static float Target(float level, float cur, float d, float margin)
        {
            if (d <= 0f) return level;
            if (d >= margin) return cur;
            float t = d / margin;
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(level, cur, t);
        }

        // -------------------------------------------------------------------------------- signs · таблички
        IEnumerator OpSigns(Result r)
        {
            List<ZDO> all = FindSigns(null);
            r.Line("signs=" + all.Count);
            foreach (ZDO s in all) r.Line("sign pos=" + F(s.GetPosition()) + " yaw=" + F(s.GetRotation().eulerAngles.y) + " text=" + Clean(s.GetString(ZDOVars.s_text)));
            yield break;
        }

        // ---------------------------------------------------------------------------------- probe · осмотр
        IEnumerator OpProbe(string name, Dictionary<string, string> c, Result r)
        {
            Frame fr = ResolveFrame(c, r);
            if (fr == null) yield break;
            float hx = GetF(c, "halfx", 45f, 1f, 200f), hz = GetF(c, "halfz", 35f, 1f, 200f), margin = GetF(c, "margin", 8f, 1f, 32f);
            List<ZoneTerrain> zones = Zones(fr, hx, hz, margin);
            r.Line("zones=" + zones.Count + " with_tc=" + zones.Count(z => z.Tc != null) + " duplicate_tc=" + zones.Count(z => z.TcCount > 1) + " bad_tc=" + zones.Count(z => z.Bad));
            yield return null;
            float level = fr.Pos.y, water = ZoneSystem.instance.m_waterLevel;
            int n = 0, wet = 0, over8 = 0, rampOver8 = 0, modified = 0;
            float min = float.MaxValue, max = float.MinValue, sum = 0f, maxDepth = 0f;
            var seen = new HashSet<long>();
            var sb = new StringBuilder("# x z height base (plan coordinates, m; absolute heights)\n");
            foreach (ZoneTerrain zt in zones)
                for (int y = 0; y <= zt.W; y++)
                    for (int x = 0; x <= zt.W; x++)
                    {
                        Vector3 w = zt.Vertex(x, y);
                        long key = ((long)Mathf.RoundToInt(w.x) << 32) ^ (uint)Mathf.RoundToInt(w.z);
                        if (!seen.Add(key)) continue;
                        Vector3 l = fr.ToLocal(w);
                        float d = OutDist(l, hx, hz);
                        if (d > margin) continue;
                        int i = y * zt.Pitch + x;
                        float cur = zt.Current(i), bs = zt.Base[i];
                        float tgt = Target(level, cur, d, margin);
                        bool reach = Mathf.Abs(tgt - bs) <= 8f;
                        if (d <= 0f)
                        {
                            n++;
                            float dh = cur - level;
                            min = Mathf.Min(min, dh); max = Mathf.Max(max, dh); sum += dh;
                            if (cur < water) { wet++; maxDepth = Mathf.Max(maxDepth, water - cur); }
                            if (!reach) over8++;
                            if (zt.ModH[i]) modified++;
                            sb.Append(F(l.x)).Append('\t').Append(F(l.z)).Append('\t').Append(F(cur)).Append('\t').Append(F(bs)).Append('\n');
                        }
                        else if (!reach) rampOver8++;
                    }
            File.WriteAllText(Path.Combine(_out, name + ".heights.tsv"), sb.ToString(), new UTF8Encoding(false));
            r.Line("area half=" + F(hx) + "x" + F(hz) + " margin=" + F(margin) + " vertices=" + n + " already_modified=" + modified);
            r.Line("level=" + F(level) + " water=" + F(water) + " level_above_water=" + F(level - water));
            if (n > 0) r.Line("ground_vs_level min=" + F(min) + " max=" + F(max) + " mean=" + F(sum / n) + " (minus = pit/water, plus = hump)");
            r.Line("under_water vertices=" + wet + " max_depth=" + F(maxDepth));
            r.Line("beyond_8m inside=" + over8 + " ramp=" + rampOver8 + " (the game does not allow raising/lowering more than 8 m from the original ground)");
            r.Line("no_build_location=" + (NoBuild(fr, hx, hz) ? "1" : "0"));
            yield return null;
            Scan s = ScanArea(fr, hx, hz, 0f, -30f, 60f);
            r.Line("player_pieces=" + s.PlayerPieces.Count + (s.PlayerPieces.Count > 0 ? " first: " + string.Join(" ", s.PlayerPieces.Take(15)) : ""));
            r.Line("to_clear=" + s.Clear.Count + " " + Kinds(s.ClearKinds));
            r.Line("ruins=" + s.Ruins + " creatures=" + s.Creatures + " items=" + s.Items + " ours=" + s.Ours + " other: " + Kinds(s.Other));
        }

        // -------------------------------------------------------------------------- dump · размеры деталей
        IEnumerator OpDump(string name, Dictionary<string, string> c, Result r)
        {
            var names = new List<string>();
            string plan = Get(c, "plan", "");
            if (plan.Length > 0)
            {
                List<PlanItem> items = ReadPlan(plan, r);
                if (items == null) yield break;
                foreach (PlanItem it in items) if (!names.Contains(it.Prefab)) names.Add(it.Prefab);
            }
            foreach (string p in Get(c, "prefabs", "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!names.Contains(p)) names.Add(p);
            var sb = new StringBuilder("# prefab\tpiece_name\tcategory\tmaterial\tmin_x,y,z\tmax_x,y,z\tsnap_points(x,y,z;...)\tcolliders\n");
            int bad = 0;
            foreach (string pn in names)
            {
                GameObject pf = ZNetScene.instance.GetPrefab(pn);
                if (pf == null) { sb.Append(pn).Append("\tMISSING\n"); bad++; continue; }
                Matrix4x4 toRoot = pf.transform.worldToLocalMatrix;
                Vector3 mn = Vector3.one * float.MaxValue, mx = Vector3.one * float.MinValue;
                int cols = 0;
                foreach (Collider col in pf.GetComponentsInChildren<Collider>(true))
                {
                    if (col.isTrigger) continue;
                    Bounds b;
                    if (col is BoxCollider bc) b = new Bounds(bc.center, bc.size);
                    else if (col is SphereCollider sc) b = new Bounds(sc.center, Vector3.one * sc.radius * 2f);
                    else if (col is CapsuleCollider cc)
                    {
                        Vector3 sz = Vector3.one * cc.radius * 2f;
                        sz[cc.direction] = Mathf.Max(cc.height, cc.radius * 2f);
                        b = new Bounds(cc.center, sz);
                    }
                    else if (col is MeshCollider mc && mc.sharedMesh != null) b = mc.sharedMesh.bounds;
                    else continue;
                    cols++;
                    Matrix4x4 m = toRoot * col.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        Vector3 w = m.MultiplyPoint3x4(corner);
                        mn = Vector3.Min(mn, w);
                        mx = Vector3.Max(mx, w);
                    }
                }
                var snaps = new List<string>();
                foreach (Transform t in pf.GetComponentsInChildren<Transform>(true))
                    if (t != pf.transform && t.CompareTag("snappoint")) snaps.Add(F(toRoot.MultiplyPoint3x4(t.position)));
                Piece piece = pf.GetComponent<Piece>();
                WearNTear wnt = pf.GetComponent<WearNTear>();
                sb.Append(pn).Append('\t').Append(piece != null ? piece.m_name : "-").Append('\t')
                  .Append(piece != null ? piece.m_category.ToString() : "-").Append('\t')
                  .Append(wnt != null ? wnt.m_materialType.ToString() : "-").Append('\t')
                  .Append(cols > 0 ? F(mn) : "-").Append('\t').Append(cols > 0 ? F(mx) : "-").Append('\t')
                  .Append(string.Join(";", snaps)).Append('\t').Append(cols).Append('\n');
            }
            File.WriteAllText(Path.Combine(_out, name + ".dump.tsv"), sb.ToString(), new UTF8Encoding(false));
            r.Line("dump prefabs=" + names.Count + " missing=" + bad + " file=out/" + name + ".dump.tsv");
            yield break;
        }

        // ------------------------------------------------------------------------------------------ plan · план
        sealed class PlanItem { public string Prefab; public Vector3 L; public float R; public int N; }

        List<PlanItem> ReadPlan(string plan, Result r)
        {
            if (!SafeName(plan)) { r.Line("error=plan must be a plain file name from plans/"); return null; }
            string path = Path.Combine(_plans, plan);
            if (!File.Exists(path)) { r.Line("error=no file plans/" + plan); return null; }
            var items = new List<PlanItem>();
            var missing = new HashSet<string>();
            int n = 0;
            foreach (string raw in File.ReadAllLines(path))
            {
                string s = raw.Trim();
                if (s.Length == 0 || s[0] == '#') continue;
                string[] a = s.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length < 5) { r.Line("error=bad plan line: " + s); return null; }
                var it = new PlanItem
                {
                    Prefab = a[0],
                    L = new Vector3(Num("x", a[1], -500f, 500f), Num("y", a[2], -100f, 300f), Num("z", a[3], -500f, 500f)),
                    R = Num("rot", a[4], -3600f, 3600f),
                    N = n++
                };
                GameObject pf = ZNetScene.instance.GetPrefab(it.Prefab);
                if (pf == null || pf.GetComponent<ZNetView>() == null) missing.Add(it.Prefab);
                items.Add(it);
            }
            if (missing.Count > 0) { r.Line("error=prefabs not in the game: " + string.Join(" ", missing)); return null; }
            r.Line("plan=" + plan + " pieces=" + items.Count);
            return items;
        }

        // ------------------------------------------------------------------------------- build · постройка
        IEnumerator OpBuild(Dictionary<string, string> c, Result r)
        {
            string id = Get(c, "id", "");
            if (!SafeName(id)) { r.Line("error=need id=<build name>"); yield break; }
            string jpath = Path.Combine(_journal, id + ".txt");
            if (File.Exists(jpath)) { r.Line("error=journal " + id + " already exists (undo it first or use another id)"); yield break; }
            List<PlanItem> plan = ReadPlan(Get(c, "plan", ""), r);
            if (plan == null) yield break;
            Frame fr = ResolveFrame(c, r);
            if (fr == null) yield break;
            float hx = GetF(c, "halfx", 45f, 1f, 200f), hz = GetF(c, "halfz", 35f, 1f, 200f), margin = GetF(c, "margin", 8f, 1f, 32f);
            float rate = GetF(c, "rate", 20f, 1f, 500f);
            bool level = GetB(c, "level", true), clear = GetB(c, "clear", true), force = GetB(c, "force", false);
            bool removeSign = GetB(c, "removesign", true);
            string paint = Get(c, "paint", "dirt");
            string creatorMode = Get(c, "creator", "sign");
            long creator = creatorMode == "sign" ? fr.Creator : creatorMode == "none" ? 0L : long.Parse(creatorMode, Inv);
            if (paint != "dirt" && paint != "paved" && paint != "cultivate" && paint != "none") { r.Line("error=paint must be dirt, paved, cultivate or none"); yield break; }
            Color paintColor = paint == "paved" ? Heightmap.m_paintMaskPaved : paint == "cultivate" ? Heightmap.m_paintMaskCultivated : Heightmap.m_paintMaskDirt;

            // EN: checks before any change
            // RU: проверки до любых изменений
            if (NoBuild(fr, hx, hz)) { r.Line("error=the site touches an area where the game forbids building (a location)"); yield break; }
            Scan scan = ScanArea(fr, hx, hz, 1f, -30f, 60f);
            if (scan.PlayerPieces.Count > 0 && !force)
            {
                r.Line("error=player pieces on the site: " + scan.PlayerPieces.Count + " (" + string.Join(" ", scan.PlayerPieces.Take(15)) + "); force=1 builds anyway");
                yield break;
            }
            if (scan.Ours > 0) { r.Line("error=pieces of an earlier build are on the site (" + scan.Ours + "), undo it first"); yield break; }
            List<ZoneTerrain> zones = (level || paint != "none") ? Zones(fr, hx, hz, margin) : new List<ZoneTerrain>();
            if (zones.Any(z => z.Bad)) { r.Line("error=a zone has terrain in the old format - not touching it"); yield break; }
            yield return null;

            using (var j = new StreamWriter(jpath, false, new UTF8Encoding(false)) { AutoFlush = true })
            {
                j.WriteLine("# P4C Builder " + Version + " build journal " + id + " " + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv));
                j.WriteLine("origin " + F(fr.Pos) + " " + F(fr.Yaw) + " " + F(hx) + " " + F(hz) + " " + F(margin));

                // EN: clearing
                // RU: расчистка
                if (clear)
                {
                    int k = 0;
                    foreach (ZDO z in scan.Clear)
                    {
                        if (z == null || !z.IsValid()) continue;
                        j.WriteLine("V " + PrefabName(z) + " " + F(z.GetPosition()));
                        DestroyZdo(z);
                        if (++k % 100 == 0) yield return null;
                    }
                    r.Line("cleared=" + k + " " + Kinds(scan.ClearKinds));
                }

                // EN: ground: levelling (like TerrainComp.LevelTerrain, but per vertex + a smooth slope) and paint
                // RU: земля: выравнивание (как TerrainComp.LevelTerrain, но по каждой вершине + плавный откос) и покраска
                if (zones.Count > 0)
                {
                    int changed = 0, clamped = 0, painted = 0;
                    GameObject tcPrefab = TcPrefab();
                    foreach (ZoneTerrain zt in zones)
                    {
                        bool touched = false;
                        for (int y = 0; y <= zt.W; y++)
                            for (int x = 0; x <= zt.W; x++)
                            {
                                float d = OutDist(fr.ToLocal(zt.Vertex(x, y)), hx, hz);
                                if (d >= margin) continue;
                                int i = y * zt.Pitch + x;
                                if (level)
                                {
                                    float tgt = Target(fr.Pos.y, zt.Current(i), d, margin);
                                    float nl = tgt - zt.Base[i];
                                    if (nl > 8f || nl < -8f) clamped++;
                                    zt.Level[i] = Mathf.Clamp(nl, -8f, 8f);
                                    zt.Smooth[i] = 0f;
                                    zt.ModH[i] = true;
                                    changed++;
                                    touched = true;
                                }
                                if (paint != "none" && d <= 0f)
                                {
                                    zt.ModP[i] = true;
                                    zt.Paint[i] = paintColor;
                                    painted++;
                                    touched = true;
                                }
                            }
                        if (!touched) continue;
                        zt.Ops++;
                        zt.LastOp = fr.Pos;
                        zt.LastRadius = Mathf.Max(hx, hz) + margin;
                        if (zt.Tc != null)
                        {
                            j.WriteLine("T have " + Id(zt.Tc.m_uid) + " " + (zt.Before != null ? Convert.ToBase64String(zt.Before) : "-"));
                            Claim(zt.Tc);
                        }
                        else
                        {
                            zt.Tc = NewZdo(tcPrefab, zt.Center, Quaternion.identity);
                            j.WriteLine("T new " + Id(zt.Tc.m_uid));
                        }
                        zt.Tc.Set(ZDOVars.s_TCData, zt.Save());
                        yield return null;
                    }
                    r.Line("terrain zones=" + zones.Count + " leveled=" + changed + " clamped_8m=" + clamped + " painted=" + painted + (paint != "none" ? "(" + paint + ")" : ""));
                }

                // EN: pieces: bottom to top, rate per second
                // RU: детали: снизу вверх, по rate в секунду
                plan.Sort((a, b) => a.L.y != b.L.y ? a.L.y.CompareTo(b.L.y) : a.N.CompareTo(b.N));
                int placed = 0;
                float budget = 0f;
                foreach (PlanItem it in plan)
                {
                    while (budget < 1f && !_cancel)
                    {
                        yield return null;
                        budget += Time.deltaTime * rate;
                    }
                    if (_cancel) { r.Line("cancelled placed=" + placed + " of " + plan.Count + " (roll back: op=undo id=" + id + ")"); break; }
                    budget -= 1f;
                    GameObject pf = ZNetScene.instance.GetPrefab(it.Prefab);
                    ZDO z = NewZdo(pf, fr.ToWorld(it.L), Quaternion.Euler(0f, fr.Yaw + it.R, 0f));
                    z.Set(TagHash, id);
                    if (creator != 0 && pf.GetComponent<Piece>() != null)
                    {
                        z.Set(ZDOVars.s_creator, creator);
                        if (fr.CreatorIndex >= 0) z.Set(ZDOVars.s_creatorIndex, fr.CreatorIndex);
                    }
                    j.WriteLine("P " + Id(z.m_uid) + " " + it.Prefab);
                    placed++;
                    if (placed % 200 == 0) r.Line("progress placed=" + placed + " of " + plan.Count);
                }
                if (!_cancel) r.Line("placed=" + placed + " creator=" + (creator == 0 ? "none" : creatorMode == "sign" ? "sign" : "id"));

                if (removeSign && fr.Sign != null && fr.Sign.IsValid() && !_cancel)
                {
                    DestroyZdo(fr.Sign);
                    r.Line("sign=removed");
                }
                j.WriteLine("# done");
            }
            r.Line("done id=" + id + " journal=journal/" + id + ".txt");
        }

        // ----------------------------------------------------------------------------------- undo · отмена
        IEnumerator OpUndo(Dictionary<string, string> c, Result r)
        {
            string id = Get(c, "id", "");
            if (!SafeName(id)) { r.Line("error=need id=<build name>"); yield break; }
            string jpath = Path.Combine(_journal, id + ".txt");
            if (!File.Exists(jpath)) { r.Line("error=no journal journal/" + id + ".txt"); yield break; }
            string[] lines = File.ReadAllLines(jpath);

            // EN: pieces: by the tag p4c_build=id in the whole world (more reliable than the journal if it was cut short)
            // RU: детали: по метке p4c_build=id во всём мире (надёжнее журнала, если он оборвался)
            var mine = AllZdos().Values.Where(z => z != null && z.IsValid() && z.GetString(TagHash) == id).ToList();
            int k = 0;
            foreach (ZDO z in mine)
            {
                DestroyZdo(z);
                if (++k % 200 == 0) yield return null;
            }
            r.Line("removed pieces=" + k);

            // EN: ground: put TCData back as it was; delete terrain records the build created
            // RU: земля: вернуть прежние TCData; удалить записи рельефа, созданные постройкой
            int restored = 0, dropped = 0, skipped = 0;
            int tcHash = TcPrefab().name.GetStableHashCode();
            foreach (string l in lines)
            {
                if (!l.StartsWith("T ", StringComparison.Ordinal)) continue;
                string[] a = l.Split(' ');
                ZDO tz = ZDOMan.instance.GetZDO(ParseId(a[2]));
                if (tz == null) continue;
                // EN: a journal line may point only at a terrain record
                // RU: строка журнала может указывать только на запись рельефа
                if (tz.GetPrefab() != tcHash) { skipped++; continue; }
                if (a[1] == "new" || a[3] == "-") { DestroyZdo(tz); dropped++; }
                else { Claim(tz); tz.Set(ZDOVars.s_TCData, Convert.FromBase64String(a[3])); restored++; }
            }
            r.Line("terrain restored=" + restored + " removed=" + dropped + (skipped > 0 ? " skipped_not_terrain=" + skipped : "") + " (cleared trees and rocks are not brought back)");
            File.Move(jpath, Path.Combine(_journal, id + ".undone-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", Inv) + ".txt"));
            r.Line("done undo id=" + id);
        }
    }
}
