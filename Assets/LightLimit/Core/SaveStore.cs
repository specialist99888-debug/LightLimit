using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace LightLimit
{
    [Serializable] sealed class SaveEnvelope { public int version = 1; public string payload, checksum; }
    public enum LoadKind { Fresh, Primary, BackupAvailable, Corrupt }
    public sealed class SaveStore
    {
        readonly string file; readonly BalanceConfig balance;
        public string LastError { get; private set; }
        public SaveStore(string directory, BalanceConfig balance)
        { file = Path.Combine(directory, "universe-v1.json"); this.balance = balance; }
        static string Hash(string s)
        {
            using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(s)));
        }
        GameState Read(string path)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return null;
                var e = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path, Encoding.UTF8));
                if (e == null || e.version != 1 || e.payload == null || e.checksum != Hash(e.payload)) return null;
                var state = JsonUtility.FromJson<GameState>(e.payload);
                return StateValidation.Valid(state, balance) ? state : null;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { LastError = ex.Message; return null; }
        }
        public LoadKind Load(out GameState s)
        {
            s = Read(file); if (s != null) return LoadKind.Primary;
            s = Read(file + ".bak"); if (s != null) return LoadKind.BackupAvailable;
            return File.Exists(file) || File.Exists(file + ".bak") ? LoadKind.Corrupt : LoadKind.Fresh;
        }
        public bool Write(GameState s)
        {
            if (!StateValidation.Valid(s, balance)) { LastError = "invalid.state"; return false; }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string payload = JsonUtility.ToJson(s);
                var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new SaveEnvelope { payload = payload, checksum = Hash(payload) }, true));
                using (var stream = new FileStream(file + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (Read(file + ".tmp") == null) throw new IOException("Save verification failed");
                if (File.Exists(file) && Read(file) != null) File.Replace(file + ".tmp", file, file + ".bak");
                else if (File.Exists(file)) File.Replace(file + ".tmp", file, null);
                else File.Move(file + ".tmp", file);
                LastError = null; return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            { LastError = ex.Message; return false; }
        }
    }
}
