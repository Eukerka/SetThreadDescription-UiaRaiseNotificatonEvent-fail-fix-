Патчер PE-импортов для старых Windows.

Новые Unity игры тянут API вроде `SetThreadDescription` / `UiaRaiseNotificationEvent`, которых нет на части Win10. Патчер заменяет SetThreadDescription+GetThreadDescription на GetLastError, UiaRaiseNotificationEvent на UiaClientsAreListening

## заюзать

1. Скачай `fiximports.exe` из [Releases](../../releases).
2. Положи в папку игры (рядом с `UnityPlayer.dll` / `GameAssembly.dll`).
3. Запусти от имени администратора.
4. Смотри лог: найдено / заменено / успех. 
5. Готово

После обновления игры Steam/лаунчер может вернуть файлы — запусти снова.

## Сборка из исходников

Нужен **.NET Framework 4.x** и `csc.exe` (обычно уже есть на Windows):

```bat
build.bat
```

Готовый бинарник: `release\fiximports.exe`.
