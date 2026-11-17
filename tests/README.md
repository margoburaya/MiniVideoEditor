Автотесты слоя данных (ограничения PK/FK, каскады, хэши, бэкап/восстановление). Запуск под Mono:

    mcs -r:System.Data -r:System.Data.DataSetExtensions -r:System.Core -r:System.Xml tests/DataLayerTests.cs \
        MiniVideoEditor/Data/*.cs MiniVideoEditor/Models/Rows.cs MiniVideoEditor/Services/Session.cs -out:t.exe && mono t.exe
