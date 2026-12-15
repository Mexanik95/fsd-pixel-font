# FSD Pixel

A bold pixel display font from the main menu of **F.S.D. - Facility Security Division**, an s&box game.
Latin, digits, punctuation and full Russian Cyrillic (including Ё and Й) plus Ukrainian І and Ї.

![FSD Pixel preview](images/preview.png)

## Download

Get `FSDPixel-Regular.ttf` from [Releases](../../releases) or from the [`fonts/`](fonts/) folder.

## Character set

![All glyphs](images/charset.png)

- Latin A–Z, digits 0–9, ASCII punctuation and symbols
- Russian Cyrillic А–Я, Ё, Й and Ukrainian І, Ї
- `« » – — … ° №`
- **Caps only:** lowercase letters are drawn as capitals.

## Usage tips

- 5×7 letters with 2-pixel strokes, smoothed with Scale2x. One font pixel = 1/8 em.
- Sharpest at sizes that are **multiples of 16 px** (16, 32, 48…).
- Digits are equal width, so counters and timers don't jitter.
- For the in-game look add a dark drop shadow (`text-shadow`).

Web / CSS:

```css
@font-face {
  font-family: "FSD Pixel";
  src: url("FSDPixel-Regular.ttf") format("truetype");
}
.title { font-family: "FSD Pixel"; font-size: 32px; }
```

In s&box just put the TTF into your project's `Assets/fonts/` and use `font-family: "FSD Pixel";`.

## Editing the font

Every glyph is drawn as text in [`source/glyphs.def`](source/glyphs.def) (`#` = pixel).
Change a letter and rebuild with .NET 10:

```
cd source
dotnet run Build.cs -- glyphs.def ../fonts/FSDPixel-Regular.ttf
```

## License

SIL Open Font License 1.1 - see [OFL.txt](OFL.txt).
Free to use, modify and embed, including in commercial projects. The font may not be sold on its own.

---

# FSD Pixel (по-русски)

Жирный пиксельный шрифт из главного меню игры **F.S.D. - Facility Security Division** (s&box).
Латиница, цифры, знаки и полная кириллица (с Ё и Й), плюс украинские І и Ї. Только заглавные: строчные рисуются заглавными.
Чётче всего на кеглях, кратных 16 px. Лицензия - SIL OFL 1.1: можно бесплатно использовать в любых
проектах, в том числе коммерческих, менять и встраивать; нельзя продавать сам шрифт отдельно.
