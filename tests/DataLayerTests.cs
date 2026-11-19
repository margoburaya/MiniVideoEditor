using System;
using System.Data;
using System.IO;
using System.Linq;
using MiniVideoEditor;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;

class T {
  static int fails = 0;
  static void Ok(bool c, string m) { Console.WriteLine((c ? "OK   " : "FAIL ") + m); if (!c) fails++; }
  static void Main() {
    Db.BaseDir = Path.Combine(Path.GetTempPath(), "mve_test_" + Guid.NewGuid().ToString("N")) + Path.DirectorySeparatorChar;
    Db.Init();
    Ok(Db.Roles.Rows.Count == 2, "roles 2");
    Ok(Db.Users.Rows.Count == 8, "users 8");
    Ok(Db.Projects.Rows.Count == 20, "projects 20: " + Db.Projects.Rows.Count);
    Ok(Db.Tracks.Rows.Count >= 40, "tracks: " + Db.Tracks.Rows.Count);
    Ok(Db.Effects.Rows.Count >= 40, "effects: " + Db.Effects.Rows.Count);
    Ok(Db.Exports.Rows.Count == 24, "exports 24");
    Console.WriteLine("types=" + Db.EffectTypes.Rows.Count + " log=" + Db.ActionLog.Rows.Count);
    // эффекты соответствуют типу дорожки (звук — только аудио и т.д.)
    bool kindsOk = Db.Effects.AsEnumerable().All(e => Queries.TypeAllowed((string)Db.Tracks.Rows.Find((int)e["TrackId"])["Kind"], (int)e["TypeId"]));
    Ok(kindsOk, "seed effects match track kinds");
    Ok(Queries.TypeOptions("Audio").All(o => Queries.TypeAllowed("Audio", (int)o.Key)) && Queries.TypeOptions("Audio").Count == 3, "audio options: " + Queries.TypeOptions("Audio").Count);
    Ok(Queries.TypeOptions("Video").Count == 9 && Queries.TypeOptions("Text").Count == 4, "video 9 / text 4");
    // reload from file
    int pc = Db.Projects.Rows.Count, ec = Db.Effects.Rows.Count;
    Db.Init();
    Ok(Db.Projects.Rows.Count == pc && Db.Effects.Rows.Count == ec, "reload from xml keeps counts");
    // password
    var admin = Db.Users.Select("Login='admin'")[0];
    Ok(PasswordHasher.Verify("admin123", (string)admin["PasswordHash"]), "hash verify ok");
    Ok(!PasswordHasher.Verify("wrong", (string)admin["PasswordHash"]), "hash verify wrong");
    Ok(!((string)admin["PasswordHash"]).Contains("admin123"), "hash not plaintext");
    // FK: add track with missing project
    var tr = Db.Tracks.NewRow(); tr["Id"] = Db.NextId(Db.Tracks); tr["ProjectId"] = 999; tr["Position"]=1; tr["Name"]="x"; tr["Kind"]="Video"; tr["StartSec"]=0.0; tr["DurationSec"]=5.0; tr["IsMuted"]=false;
    string err;
    Ok(!Db.TryAdd(Db.Tracks, tr, out err), "FK add rejected: " + err);
    Ok(Db.Tracks.Rows.Count >= 40 && !Db.Tracks.AsEnumerable().Any(r => (int)r["ProjectId"] == 999), "bad row not in table");
    // unique login
    var u = Db.Users.NewRow(); u["Id"]=Db.NextId(Db.Users); u["Login"]="admin"; u["PasswordHash"]="x"; u["FullName"]="d"; u["RoleId"]=2; u["IsActive"]=true; u["CreatedAt"]=DateTime.Now;
    Ok(!Db.TryAdd(Db.Users, u, out err), "unique login rejected: " + err);
    // restrict: type in use
    int usedType = (int)Db.Effects.Rows[0]["TypeId"];
    Ok(!Db.TryDelete(Db.EffectTypes.Rows.Find(usedType), out err), "restrict delete used type: " + err);
    Ok(Db.EffectTypes.Rows.Find(usedType) != null, "type still exists");
    // restrict: owner with projects
    Ok(!Db.TryDelete(Db.Users.Rows.Find(2), out err), "restrict delete owner: " + err);
    // cascade: project
    int tracksBefore = Db.Tracks.Rows.Count, effBefore = Db.Effects.Rows.Count;
    int p1Tracks = Db.Tracks.AsEnumerable().Count(r => (int)r["ProjectId"] == 1);
    Ok(Db.TryDelete(Db.Projects.Rows.Find(1), out err), "cascade delete project: " + err);
    Ok(Db.Tracks.Rows.Count == tracksBefore - p1Tracks, "tracks cascaded");
    Ok(Db.Effects.Rows.Count < effBefore, "effects cascaded");
    Ok(Db.Projects.Rows.Count == 19, "project gone");
    // setnull: delete a user with no projects after reassigning? user 8 owns? try user 8
    var ownsAny = Db.Projects.AsEnumerable().Any(r => (int)r["OwnerId"] == 8);
    Console.WriteLine("user8 owns projects: " + ownsAny);
    // update
    var pr = Db.Projects.Rows.Find(2);
    Ok(Db.TryUpdate(pr, r => r["Name"] = "Новое имя", out err), "update ok");
    Ok(!Db.TryUpdate(pr, r => r["OwnerId"] = 777, out err), "update FK rejected: " + err);
    Ok((int)Db.Projects.Rows.Find(2)["OwnerId"] != 777, "owner unchanged after failed update");
    // log
    Session.Start(admin);
    Db.Log("test", "d");
    Ok(Db.ActionLog.Rows.Count == 13, "log added");
    // backup/restore
    string bk = Db.Backup();
    Ok(File.Exists(bk), "backup created");
    Db.TryDelete(Db.Projects.Rows.Find(3), out err);
    Ok(Db.Projects.Rows.Count == 18, "deleted another");
    Db.Restore(bk);
    Ok(Db.Projects.Rows.Count == 19, "restore returns 19: " + Db.Projects.Rows.Count);
    // bad restore
    File.WriteAllText(Path.Combine(Db.BaseDir, "bad.xml"), "<x>not valid");
    try { Db.Restore(Path.Combine(Db.BaseDir, "bad.xml")); Ok(false, "bad restore should throw"); } catch (Exception) { Ok(true, "bad restore throws"); }
    Ok(Db.Projects.Rows.Count == 19, "db intact after bad restore");
    // reset
    Db.ResetToSeed();
    Ok(Db.Projects.Rows.Count == 20, "reset to seed");
    Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILED");
  }
}
