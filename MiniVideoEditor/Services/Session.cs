using System.Data;
using MiniVideoEditor.Data;

namespace MiniVideoEditor
{
    /// <summary>Текущий вошедший пользователь и его роль (разграничение прав).</summary>
    public static class Session
    {
        public static int UserId { get; private set; }
        public static string Login { get; private set; }
        public static string FullName { get; private set; }
        public static string RoleName { get; private set; }
        public static bool IsLoggedIn { get { return UserId != 0; } }
        public static bool IsAdmin { get { return RoleName == "Admin"; } }
        public static string RoleText { get { return Labels.Role(RoleName); } }

        public static void Start(DataRow user)
        {
            UserId = (int)user["Id"];
            Login = (string)user["Login"];
            FullName = (string)user["FullName"];
            RoleName = (string)Db.Roles.Rows.Find((int)user["RoleId"])["Name"];
        }

        public static void End()
        {
            UserId = 0; Login = null; FullName = null; RoleName = null;
        }
    }

    /// <summary>Русские подписи для внутренних значений.</summary>
    public static class Labels
    {
        public static string Role(string r) { return r == "Admin" ? "Администратор" : "Пользователь"; }

        public static string Kind(string k)
        {
            switch (k) { case "Video": return "Видео"; case "Audio": return "Аудио"; case "Text": return "Титры"; default: return k; }
        }

        /// <summary>Категории эффектов, доступные для дорожки данного типа: звук — только аудио, видео — только видео и т.д.</summary>
        public static string[] CategoriesFor(string kind)
        {
            switch (kind)
            {
                case "Audio": return new[] { "Аудио" };
                case "Text": return new[] { "Текст", "Переход" };
                default: return new[] { "Переход", "Фильтр", "Время" };
            }
        }

        public static string CategoriesText(string kind) { return string.Join(", ", CategoriesFor(kind)); }

        public static readonly string[] Statuses = { "Черновик", "В работе", "Готов" };
        public static readonly string[] Resolutions = { "1280x720", "1920x1080", "2560x1440", "3840x2160" };
        public static readonly int[] FpsList = { 24, 25, 30, 60 };
    }
}
