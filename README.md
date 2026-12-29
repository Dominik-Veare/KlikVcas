# Klik včas

**Česky** | [English](README.en.md)

Plánovač kliknutí myší pro Windows. Vybereš místo na obrazovce, čas a dny a aplikace tam ve správnou chvíli klikne.

![Kalendář s naplánovanými kliky](docs/kalendar.png)

## Co umí

- **Plánování v kalendáři:** na jeden den, víc vybraných dní, denně, Po–Pá nebo ve zvolené dny v týdnu.
- **Přesný čas:** od `15:00` až po `15:00:05.250`.
- **Víc kliků:** libovolný počet plánů, u každého počet kliknutí a rozestup mezi nimi.
- **Výběr místa:** kliknutím přímo na obrazovce, klávesou F8 nebo zadáním souřadnic. Funguje i na více monitorech.
- **Svátky a volno:** české státní svátky zná sama, dny volna si označíš v kalendáři.
- **Rychlé akce:** tlačítka Odchod a Příchod s předem nastaveným časem a místem.
- **Náhodný posun:** klik může proběhnout náhodně až o zadaný počet sekund později nebo dříve. U nového kliku je vypnutý, rychlé akce mají 20 s.
- **Historie:** u každého kliku je vidět, jestli prošel a s jakou odchylkou.
- **Běh na pozadí:** okno se schová k hodinám, odpočet může ukazovat malý časovač.
- **Světlý a tmavý vzhled**.

<details>
<summary>Další obrázky</summary>

![Seznam plánů](docs/plany.png)

![Přehled v tmavém vzhledu](docs/prehled-tmavy.png)

</details>

## Jak ji získat

Potřebuješ Windows 10 nebo 11. Nic dalšího se neinstaluje, překladač i .NET Framework 4 jsou součástí Windows.

1. Nahoře na této stránce dej **Code → Download ZIP** a archiv rozbal.
2. Spusť `build.bat`. Vedle něj vznikne `KlikVcas.exe`.
3. Spusť `KlikVcas.exe`.

## První klik

1. Dej **Nový klik** (Ctrl+N), zadej čas a vyber dny.
2. Dej **Vybrat na obrazovce** a klikni na místo, kam se má klikat.
3. Dej **Uložit a zapnout**. Okno pak můžeš minimalizovat.

Nejdřív si to vyzkoušej za minutu na neškodném místě.

## Kdy klik neprojde

- **Zamčená obrazovka:** Windows klik nepustí.
- **Vypnutý nebo uspaný počítač:** klik se přeskočí. Opožděně se provede nejvýš do 5 sekund.
- **Vypnutý plánovač nebo zavřená aplikace:** nic se neklikne.
- **Program spuštěný jako správce:** Windows do něj běžné aplikaci klikat nedovolí.

Kliká se na souřadnice obrazovky, ne na konkrétní tlačítko. Když se okno posune, klikne se vedle.

## Data a soukromí

Nastavení, plány a historie jsou ve složce `%AppData%\KlikVcas`. Aplikace nic neposílá na internet.

## Zdrojový kód

Celá aplikace je v jednom souboru `KlikVcas.cs` (C# 5, Windows Forms) a nepoužívá žádné knihovny navíc. Seznam změn je v [CHANGELOG.md](CHANGELOG.md).

## Licence

[MIT](LICENSE)
