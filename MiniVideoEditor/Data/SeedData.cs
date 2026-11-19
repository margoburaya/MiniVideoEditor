using System;
using System.Data;

namespace MiniVideoEditor.Data
{
    /// <summary>Тестовые данные: 2 роли, 8 пользователей, 12 типов эффектов, 20 проектов, 50 дорожек, ~100 эффектов, 24 экспорта.</summary>
    public static class SeedData
    {
        private static readonly string[] ProjectNames =
        {
            "Свадебный клип", "Обзор смартфона", "Туристический влог", "Учебный ролик по физике", "Реклама кофейни",
            "Музыкальный клип", "Спортивный хайлайт", "Новостной выпуск", "Подкаст (видеоверсия)", "Кулинарный мастер-класс",
            "Отчёт о конференции", "Трейлер короткометражки", "Видеопоздравление", "Обзор настольной игры", "Прогулка по городу",
            "Презентация стартапа", "Урок гитары", "Таймлапс стройки", "Интервью с фермером", "Итоги учебного года"
        };

        private static readonly string[][] Types =
        {
            new[] { "Плавное появление", "Переход", "opacity=0..1" },
            new[] { "Плавное затухание", "Переход", "opacity=1..0" },
            new[] { "Наплыв", "Переход", "mode=dissolve" },
            new[] { "Размытие", "Фильтр", "radius=4" },
            new[] { "Яркость", "Фильтр", "level=+20" },
            new[] { "Контраст", "Фильтр", "level=+15" },
            new[] { "Чёрно-белое", "Фильтр", "saturation=0" },
            new[] { "Сепия", "Фильтр", "tone=warm" },
            new[] { "Изменение скорости", "Время", "speed=1.5x" },
            new[] { "Громкость", "Аудио", "gain=+3dB" },
            new[] { "Эхо", "Аудио", "delay=250ms" },
            new[] { "Шумоподавление", "Аудио", "threshold=-40dB" },
            new[] { "Наложение титров", "Текст", "font=Segoe UI;size=48" }
        };

        public static void Fill(DataSet ds)
        {
            var rnd = new Random(42);
            DateTime now = DateTime.Now;

            AddRow(ds, "Roles", 1, "Admin");
            AddRow(ds, "Roles", 2, "User");

            string[] names =
            {
                "Администратор системы", "Петров Пётр Петрович", "Сидорова Анна Игоревна", "Кузнецов Дмитрий Олегович",
                "Орлова Мария Сергеевна", "Волков Артём Андреевич", "Зайцева Полина Денисовна", "Морозов Кирилл Максимович"
            };
            for (int i = 0; i < names.Length; i++)
            {
                string login = i == 0 ? "admin" : "user" + i;
                string pass = i == 0 ? "admin123" : "user123";
                AddRow(ds, "Users", i + 1, login, PasswordHasher.Hash(pass), names[i], i == 0 ? 1 : 2, true, now.AddDays(-90 + i * 3));
            }

            for (int i = 0; i < Types.Length; i++)
                AddRow(ds, "EffectTypes", i + 1, Types[i][0], Types[i][1], Types[i][2]);

            string[] statuses = Labels.Statuses;
            int[] fps = Labels.FpsList;
            for (int i = 0; i < ProjectNames.Length; i++)
            {
                AddRow(ds, "Projects", i + 1, ProjectNames[i], "Монтаж: " + ProjectNames[i].ToLower(),
                    statuses[i % 3], 2 + (i % 7) , Labels.Resolutions[1 + (i % 3 == 2 ? 1 : 0) - (i % 4 == 0 ? 1 : 0)],
                    fps[i % 4], now.AddDays(-i * 2 - 1));
            }
            // владелец администратору тоже нужен
            ds.Tables["Projects"].Rows.Find(4)["OwnerId"] = 1;
            ds.Tables["Projects"].Rows.Find(9)["OwnerId"] = 1;

            int trackId = 1, effId = 1;
            for (int p = 1; p <= ProjectNames.Length; p++)
            {
                string[][] tr = p % 2 == 0
                    ? new[] { new[] { "Видео 1", "Video" }, new[] { "Аудио 1", "Audio" }, new[] { "Титры", "Text" } }
                    : new[] { new[] { "Видео 1", "Video" }, new[] { "Аудио 1", "Audio" } };
                if (p % 5 == 0) tr = new[] { new[] { "Видео 1", "Video" }, new[] { "Видео 2", "Video" }, new[] { "Аудио 1", "Audio" } };
                for (int k = 0; k < tr.Length; k++)
                {
                    double dur = 30 + rnd.Next(0, 24) * 10;
                    double start = k == 2 ? 5 : 0;
                    AddRow(ds, "Tracks", trackId, p, k + 1, tr[k][0], tr[k][1], start, dur, tr[k][1] == "Audio" && p % 7 == 0);

                    int n = 1 + rnd.Next(0, 3);
                    for (int e = 0; e < n; e++)
                    {
                        int typeId = PickType(tr[k][1], rnd);
                        double eDur = Math.Min(dur - 1, 2 + rnd.Next(0, 8));
                        double eStart = Math.Round(rnd.NextDouble() * (dur - eDur), 1);
                        AddRow(ds, "Effects", effId++, trackId, typeId, eStart, eDur, 10 + rnd.Next(0, 9) * 10, Types[typeId - 1][2]);
                    }
                    trackId++;
                }
            }

            string[] formats = { "MP4", "MP4", "WebM", "MOV", "AVI", "GIF" };
            for (int i = 1; i <= 24; i++)
            {
                int pid = 1 + (i * 7) % ProjectNames.Length;
                int uid = (int)ds.Tables["Projects"].Rows.Find(pid)["OwnerId"];
                string res = (string)ds.Tables["Projects"].Rows.Find(pid)["Resolution"];
                AddRow(ds, "Exports", i, pid, uid, formats[i % formats.Length], res, fps[i % 4],
                    Math.Round(20 + rnd.NextDouble() * 600, 1), now.AddDays(-i).AddMinutes(-i * 13));
            }

            string[] acts = { "Вход", "Создание проекта", "Добавление дорожки", "Добавление эффекта", "Экспорт проекта", "Выход" };
            for (int i = 1; i <= 12; i++)
            {
                int uid = 1 + i % 8;
                AddRow(ds, "ActionLog", i, now.AddHours(-i * 5), uid, uid == 1 ? "admin" : "user" + (uid - 1), acts[i % acts.Length], "Демонстрационная запись");
            }
            ds.AcceptChanges();
        }

        private static int PickType(string kind, Random rnd)
        {
            if (kind == "Audio") return 10 + rnd.Next(0, 3);          // Громкость, Эхо, Шумоподавление
            if (kind == "Text") return rnd.Next(0, 2) == 0 ? 13 : 1 + rnd.Next(0, 3);   // титры или переход
            return 1 + rnd.Next(0, 9);                                  // переходы, фильтры, скорость
        }

        private static void AddRow(DataSet ds, string table, params object[] values)
        {
            var t = ds.Tables[table];
            t.Rows.Add(values);
        }
    }
}
