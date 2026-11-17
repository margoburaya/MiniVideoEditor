using System;

namespace MiniVideoEditor.Models
{
    public class ProjectRow
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Status { get; set; }
        public int OwnerId { get; set; }
        public string Owner { get; set; }
        public string Resolution { get; set; }
        public int Fps { get; set; }
        public string Format { get { return Resolution + " @ " + Fps; } }
        public DateTime CreatedAt { get; set; }
        public int TracksCount { get; set; }
        public int EffectsCount { get; set; }
        public double DurationSec { get; set; }
        public string DurationText
        {
            get { var ts = TimeSpan.FromSeconds(DurationSec); return ((int)ts.TotalMinutes).ToString("00") + ":" + ts.Seconds.ToString("00"); }
        }
    }

    public class TrackRow
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int Position { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public string KindText { get; set; }
        public double StartSec { get; set; }
        public double DurationSec { get; set; }
        public bool IsMuted { get; set; }
        public string MutedText { get { return IsMuted ? "да" : "нет"; } }
        public int EffectsCount { get; set; }
    }

    public class EffectRow
    {
        public int Id { get; set; }
        public int TrackId { get; set; }
        public int TypeId { get; set; }
        public string TypeName { get; set; }
        public string Category { get; set; }
        public double StartSec { get; set; }
        public double DurationSec { get; set; }
        public int Intensity { get; set; }
        public string Params { get; set; }
    }

    public class UserRow
    {
        public int Id { get; set; }
        public string Login { get; set; }
        public string FullName { get; set; }
        public string RoleName { get; set; }
        public string RoleText { get; set; }
        public bool IsActive { get; set; }
        public string ActiveText { get { return IsActive ? "активен" : "заблокирован"; } }
        public DateTime CreatedAt { get; set; }
        public int ProjectsCount { get; set; }
    }

    public class EffectTypeRow
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string DefaultParams { get; set; }
        public int UsedCount { get; set; }
    }

    public class LogRow
    {
        public int Id { get; set; }
        public DateTime At { get; set; }
        public string UserLogin { get; set; }
        public string Action { get; set; }
        public string Details { get; set; }
    }

    public class SearchHit
    {
        public string Kind { get; set; }
        public string Title { get; set; }
        public string Info { get; set; }
        public string ProjectName { get; set; }
        public int ProjectId { get; set; }   // 0 — не относится к проекту (пользователь, тип эффекта)
    }

    public class Option
    {
        public object Key { get; set; }
        public string Text { get; set; }
        public Option() { }
        public Option(object key, string text) { Key = key; Text = text; }
    }
}
