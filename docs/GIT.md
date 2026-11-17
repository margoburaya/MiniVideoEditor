# Работа с Git и GitHub

## 1. Публикация на GitHub (один раз)
1. На github.com создайте **пустой** репозиторий (без README), например `MiniVideoEditor`.
2. В папке проекта (где лежит этот файл и папка `.git`):
```
git remote add origin https://github.com/<ваш-логин>/MiniVideoEditor.git
git push -u origin --all
git push origin --tags
```

## 2. Своё имя в коммитах
История в архиве подготовлена с автором «Student». Чтобы автором были вы:
```
git config user.name  "Ваше Имя"
git config user.email "you@example.com"
git rebase -r --root --exec "git commit --amend --no-edit --reset-author"
```
(делать до публикации; после — потребуется `git push --force`).

## 3. Что показать на защите
| Что | Команда |
|---|---|
| история коммитов | `git log --oneline --graph --all --decorate` |
| ветки | `git branch -a` |
| слияние | в истории видны коммиты «Merge branch …» (`git log --merges`) |
| откат изменений | в истории есть коммит «Revert …» (`git log --grep=Revert`) |
| что изменил коммит | `git show <хэш>` |

## 4. Показать самому (живая демонстрация)
```
git switch -c feature/demo            # новая ветка
# ...правка любого файла...
git add -A && git commit -m "Демо: правка"
git switch main
git merge --no-ff feature/demo        # слияние
git revert HEAD                        # откат слияния новым коммитом (git revert -m 1 HEAD)
git reset --hard <хэш>                 # жёсткий откат к коммиту (только локально!)
git restore <файл>                     # отменить несохранённые правки файла
```
Разница: `revert` создаёт новый коммит, отменяющий старый (безопасно для опубликованной истории); `reset --hard` переписывает историю (только для локальных коммитов).

## 5. Ветки в проекте
* `main` — стабильная версия;
* `feature/*` — отдельные функции (вход и роли, редактор, отчёты, анимации), каждая влита в `main` через merge.
