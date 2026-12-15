// FSD Pixel: glyphs.def (пиксели 5×7 bold, как в меню) → Scale2x → контуры → TTF.
// Запуск: dotnet run Build.cs -- <glyphs.def> <out.ttf>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

var defPath = args[0];
var outPath = args[1];

const int Px = 128;          // базовый пиксель, ед. (em = 1024 → заглавная 7 px = 896)
const int Hp = Px / 2;       // пиксель после Scale2x
const int Em = 1024;
const int Above = 3, Below = 2, Cap = 7, Rows = Above + Cap + Below;

// ── Разбор ──
var glyphs = new List<(int code, string name, bool[,] px, int width)>();
var aliases = new List<(int code, int target)>();
var lines = File.ReadAllLines( defPath );
for ( int i = 0; i < lines.Length; i++ )
{
	var l = lines[i];
	if ( l.StartsWith( "=" ) )
	{
		var p = l.Substring( 1 ).Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		aliases.Add( (char.ConvertToUtf32( p[0], 0 ), char.ConvertToUtf32( p[1], 0 )) );
		continue;
	}
	if ( !l.StartsWith( "@" ) ) continue;
	var tok = l.Substring( 1 ).Split( ' ' )[0];
	int code = tok.StartsWith( "U+" ) && tok.Length > 2 ? Convert.ToInt32( tok.Substring( 2 ), 16 ) : char.ConvertToUtf32( tok, 0 );
	var up = new List<string>(); var cap = new List<string>(); var down = new List<string>();
	for ( i++; i < lines.Length && lines[i].Trim().Length > 0; i++ )
	{
		var r = lines[i].TrimEnd();
		if ( r.StartsWith( "^" ) ) up.Add( r.Substring( 1 ) );
		else if ( r.StartsWith( "v" ) ) down.Add( r.Substring( 1 ) );
		else cap.Add( r );
	}
	if ( cap.Count != Cap ) throw new Exception( $"{tok}: {cap.Count} строк вместо {Cap}" );
	var all = new List<string>();
	for ( int k = 0; k < Above - up.Count; k++ ) all.Add( "" );
	all.AddRange( up ); all.AddRange( cap ); all.AddRange( down );
	while ( all.Count < Rows ) all.Add( "" );
	int w = all.Max( r => r.Length );
	var px = new bool[w, Rows];
	for ( int y = 0; y < Rows; y++ )
		for ( int x = 0; x < all[y].Length; x++ ) px[x, y] = all[y][x] == '#';
	glyphs.Add( (code, tok, px, w) );
}

// Строчные → заглавные (латиница, кириллица, ё).
var byCode = glyphs.ToDictionary( g => g.code, g => g );
foreach ( var (code, target) in aliases ) byCode[code] = byCode[target] with { code = code };
foreach ( var g in byCode.Values.ToList() )
{
	var lower = char.ConvertToUtf32( char.ToLowerInvariant( char.ConvertFromUtf32( g.code )[0] ).ToString(), 0 );
	if ( lower != g.code && !byCode.ContainsKey( lower ) ) byCode[lower] = g with { code = lower };
}

// ── Scale2x и контуры ──
static bool Get( bool[,] m, int x, int y ) => x >= 0 && y >= 0 && x < m.GetLength( 0 ) && y < m.GetLength( 1 ) && m[x, y];

static bool[,] Scale2x( bool[,] s )
{
	int w = s.GetLength( 0 ), h = s.GetLength( 1 );
	var d = new bool[w * 2, h * 2];
	for ( int y = 0; y < h; y++ )
		for ( int x = 0; x < w; x++ )
		{
			bool B = Get( s, x, y - 1 ), D = Get( s, x - 1, y ), E = s[x, y], F = Get( s, x + 1, y ), H = Get( s, x, y + 1 );
			bool e0 = E, e1 = E, e2 = E, e3 = E;
			if ( B != H && D != F ) { e0 = D == B ? D : E; e1 = B == F ? F : E; e2 = D == H ? D : E; e3 = H == F ? F : E; }
			d[x * 2, y * 2] = e0; d[x * 2 + 1, y * 2] = e1; d[x * 2, y * 2 + 1] = e2; d[x * 2 + 1, y * 2 + 1] = e3;
		}
	return d;
}

// Контуры по границе клеток; ось y вверх, обход по часовой (заливка справа), как требует TrueType.
static List<List<(int x, int y)>> Trace( bool[,] m )
{
	int w = m.GetLength( 0 ), h = m.GetLength( 1 );
	// Клетка (cx, cy) сверху вниз → в координатах y-вверх: x от cx до cx+1, y от h-cy-1 до h-cy.
	var edges = new Dictionary<(int, int), List<(int, int)>>();
	void Add( (int, int) a, (int, int) b ) { if ( !edges.TryGetValue( a, out var l ) ) edges[a] = l = new(); l.Add( b ); }
	for ( int cy = 0; cy < h; cy++ )
		for ( int cx = 0; cx < w; cx++ )
		{
			if ( !m[cx, cy] ) continue;
			int x0 = cx, x1 = cx + 1, y0 = h - cy - 1, y1 = h - cy;
			if ( !Get( m, cx, cy - 1 ) ) Add( (x0, y1), (x1, y1) ); // верх →
			if ( !Get( m, cx + 1, cy ) ) Add( (x1, y1), (x1, y0) ); // право ↓
			if ( !Get( m, cx, cy + 1 ) ) Add( (x1, y0), (x0, y0) ); // низ ←
			if ( !Get( m, cx - 1, cy ) ) Add( (x0, y0), (x0, y1) ); // лево ↑
		}
	var loops = new List<List<(int x, int y)>>();
	while ( edges.Count > 0 )
	{
		var start = edges.Keys.First();
		var loop = new List<(int x, int y)>();
		var cur = start; (int, int) prev = start;
		do
		{
			var outs = edges[cur];
			(int, int) next;
			if ( outs.Count == 1 || loop.Count == 0 ) next = outs[0];
			else
			{
				// Развилка (касание по диагонали): поворачиваем направо - области не сливаются.
				var (dx, dy) = (cur.Item1 - prev.Item1, cur.Item2 - prev.Item2);
				var right = (dy, -dx);
				next = outs.FirstOrDefault( o => ( o.Item1 - cur.Item1, o.Item2 - cur.Item2 ) == right, outs[0] );
			}
			outs.Remove( next );
			if ( outs.Count == 0 ) edges.Remove( cur );
			loop.Add( cur );
			prev = cur; cur = next;
		} while ( cur != start || edges.ContainsKey( start ) && loop.Count == 0 );
		// Убрать точки на прямой.
		var simple = new List<(int x, int y)>();
		for ( int k = 0; k < loop.Count; k++ )
		{
			var a = loop[( k - 1 + loop.Count ) % loop.Count]; var b = loop[k]; var c = loop[( k + 1 ) % loop.Count];
			if ( ( b.x - a.x ) * ( c.y - b.y ) - ( b.y - a.y ) * ( c.x - b.x ) != 0 ) simple.Add( b );
		}
		loops.Add( simple );
	}
	return loops;
}

// ── Глифы ──
var order = byCode.Values.OrderBy( g => g.code ).ToList();
var glyf = new List<byte[]>();
var adv = new List<int>(); var lsbs = new List<int>();
int xMinAll = 0, yMinAll = 0, xMaxAll = 0, yMaxAll = 0, maxPts = 0, maxCont = 0;
var bbox = new List<(int, int, int, int)>();

byte[] BuildGlyph( List<List<(int x, int y)>> loops, out (int, int, int, int) bb )
{
	bb = (0, 0, 0, 0);
	if ( loops.Count == 0 ) return Array.Empty<byte>();
	var pts = loops.SelectMany( l => l ).ToList();
	int xmin = pts.Min( p => p.x ), xmax = pts.Max( p => p.x ), ymin = pts.Min( p => p.y ), ymax = pts.Max( p => p.y );
	bb = (xmin, ymin, xmax, ymax);
	maxPts = Math.Max( maxPts, pts.Count ); maxCont = Math.Max( maxCont, loops.Count );
	var ms = new MemoryStream(); var bw = new BE( ms );
	bw.I16( (short)loops.Count ); bw.I16( (short)xmin ); bw.I16( (short)ymin ); bw.I16( (short)xmax ); bw.I16( (short)ymax );
	int end = -1; foreach ( var l in loops ) { end += l.Count; bw.U16( (ushort)end ); }
	bw.U16( 0 ); // инструкций нет
	foreach ( var p in pts ) bw.U8( 1 ); // на кривой, x/y по 2 байта
	int px0 = 0; foreach ( var p in pts ) { bw.I16( (short)( p.x - px0 ) ); px0 = p.x; }
	int py0 = 0; foreach ( var p in pts ) { bw.I16( (short)( p.y - py0 ) ); py0 = p.y; }
	while ( ms.Length % 4 != 0 ) bw.U8( 0 );
	return ms.ToArray();
}

// .notdef - рамка.
{
	var nd = new bool[6, Rows];
	for ( int y = Above; y < Above + Cap; y++ ) for ( int x = 0; x < 6; x++ ) nd[x, y] = y == Above || y == Above + Cap - 1 || x == 0 || x == 5;
	var loops = Trace( Scale2x( nd ) ).Select( l => l.Select( p => (p.x * Hp, p.y * Hp - Below * Px) ).ToList() ).ToList();
	glyf.Add( BuildGlyph( loops, out var bb ) ); adv.Add( 7 * Px ); lsbs.Add( bb.Item1 ); bbox.Add( bb );
}
foreach ( var g in order )
{
	var s = Scale2x( g.px );
	var loops = Trace( s ).Select( l => l.Select( p => (p.x * Hp, p.y * Hp - Below * Px) ).ToList() ).ToList();
	glyf.Add( BuildGlyph( loops, out var bb ) );
	adv.Add( ( g.width + 1 ) * Px ); lsbs.Add( bb.Item1 ); bbox.Add( bb );
	if ( glyf[^1].Length > 0 ) { xMinAll = Math.Min( xMinAll, bb.Item1 ); yMinAll = Math.Min( yMinAll, bb.Item2 ); xMaxAll = Math.Max( xMaxAll, bb.Item3 ); yMaxAll = Math.Max( yMaxAll, bb.Item4 ); }
}
int numGlyphs = glyf.Count;

// ── Таблицы ──
var tables = new SortedDictionary<string, byte[]>( StringComparer.Ordinal );
byte[] Make( Action<BE> f ) { var ms = new MemoryStream(); f( new BE( ms ) ); return ms.ToArray(); }

// glyf + loca
var glyfAll = new MemoryStream(); var loca = new List<uint>();
foreach ( var g in glyf ) { loca.Add( (uint)glyfAll.Length ); glyfAll.Write( g ); }
loca.Add( (uint)glyfAll.Length );
tables["glyf"] = glyfAll.ToArray();
tables["loca"] = Make( b => { foreach ( var o in loca ) b.U32( o ); } );

int ascent = ( Cap ) * Px, winAscent = ( Cap + Above ) * Px, descent = Below * Px;
tables["head"] = Make( b =>
{
	b.U32( 0x00010000 ); b.U32( 0x00010000 ); b.U32( 0 ); b.U32( 0x5F0F3CF5 );
	b.U16( 0x000B ); b.U16( Em );
	long t = (long)( DateTime.UtcNow - new DateTime( 1904, 1, 1 ) ).TotalSeconds; b.I64( t ); b.I64( t );
	b.I16( (short)xMinAll ); b.I16( (short)yMinAll ); b.I16( (short)xMaxAll ); b.I16( (short)yMaxAll );
	b.U16( 0 ); b.U16( 8 ); b.I16( 2 ); b.I16( 1 ); b.I16( 0 );
} );
tables["hhea"] = Make( b =>
{
	b.U32( 0x00010000 ); b.I16( (short)ascent ); b.I16( (short)-descent ); b.I16( (short)( Above * Px ) );
	b.U16( (ushort)adv.Max() ); b.I16( (short)lsbs.Min() ); b.I16( 0 ); b.I16( (short)xMaxAll );
	b.I16( 1 ); b.I16( 0 ); b.I16( 0 ); b.I16( 0 ); b.I16( 0 ); b.I16( 0 ); b.I16( 0 ); b.I16( 0 ); b.U16( (ushort)numGlyphs );
} );
tables["maxp"] = Make( b =>
{
	b.U32( 0x00010000 ); b.U16( (ushort)numGlyphs ); b.U16( (ushort)maxPts ); b.U16( (ushort)maxCont );
	b.U16( 0 ); b.U16( 0 ); b.U16( 2 ); b.U16( 0 ); b.U16( 0 ); b.U16( 0 ); b.U16( 0 ); b.U16( 0 ); b.U16( 0 ); b.U16( 0 ); b.U16( 0 );
} );
tables["hmtx"] = Make( b => { for ( int k = 0; k < numGlyphs; k++ ) { b.U16( (ushort)adv[k] ); b.I16( (short)lsbs[k] ); } } );
var codes = order.Select( g => g.code ).Where( c => c <= 0xFFFF ).ToList();
tables["OS/2"] = Make( b =>
{
	b.U16( 4 ); b.I16( (short)( adv.Average() ) ); b.U16( 400 ); b.U16( 5 ); b.U16( 0 );
	b.I16( 650 ); b.I16( 700 ); b.I16( 0 ); b.I16( 140 ); b.I16( 650 ); b.I16( 700 ); b.I16( 0 ); b.I16( 480 );
	b.I16( 64 ); b.I16( 300 ); b.I16( 0 );
	b.Bytes( new byte[10] ); // panose
	b.U32( 1u | 2u | ( 1u << 9 ) ); b.U32( 0 ); b.U32( 0 ); b.U32( 0 ); // Basic Latin, Latin-1, Cyrillic
	b.Bytes( Encoding.ASCII.GetBytes( "NONE" ) );
	b.U16( 0x40 | 0x80 ); b.U16( (ushort)codes.Min() ); b.U16( (ushort)codes.Max() );
	b.I16( (short)ascent ); b.I16( (short)-descent ); b.I16( (short)( Above * Px ) );
	b.U16( (ushort)winAscent ); b.U16( (ushort)descent );
	b.U32( 1u | ( 1u << 2 ) ); b.U32( 0 ); // cp1252, cp1251
	b.I16( (short)( Cap * Px ) ); b.I16( (short)( Cap * Px ) ); b.U16( 0 ); b.U16( 0x20 ); b.U16( 1 );
} );
tables["post"] = Make( b => { b.U32( 0x00030000 ); b.U32( 0 ); b.I16( -Px ); b.I16( Px ); b.U32( 0 ); b.U32( 0 ); b.U32( 0 ); b.U32( 0 ); b.U32( 0 ); } );

// cmap: формат 4, сегмент на символ.
tables["cmap"] = Make( b =>
{
	var segs = codes.Select( c => (start: c, end: c, delta: ( order.FindIndex( g => g.code == c ) + 1 - c )) ).ToList();
	segs.Add( (0xFFFF, 0xFFFF, 1) );
	int n = segs.Count; int sr = 2; int es = 0; while ( sr * 2 <= n * 2 ) { sr *= 2; es++; }
	sr = 1 << es; sr *= 2;
	var sub = Make( s =>
	{
		s.U16( 4 ); s.U16( (ushort)( 16 + 8 * n ) ); s.U16( 0 ); s.U16( (ushort)( n * 2 ) );
		int range = 2 * ( 1 << (int)Math.Floor( Math.Log2( n ) ) ); s.U16( (ushort)range ); s.U16( (ushort)Math.Floor( Math.Log2( n ) ) ); s.U16( (ushort)( 2 * n - range ) );
		foreach ( var g in segs ) s.U16( (ushort)g.end ); s.U16( 0 );
		foreach ( var g in segs ) s.U16( (ushort)g.start );
		foreach ( var g in segs ) s.U16( (ushort)( g.delta & 0xFFFF ) );
		foreach ( var g in segs ) s.U16( 0 );
	} );
	b.U16( 0 ); b.U16( 1 ); b.U16( 3 ); b.U16( 1 ); b.U32( 12 ); b.Bytes( sub );
} );

// name
string[] names =
{
	"Copyright 2026 Mexanik95 (F.S.D.). Pixel letters from the F.S.D. menu.", "FSD Pixel", "Regular", "FSD Pixel Regular 1.000",
	"FSD Pixel Regular", "Version 1.000", "FSDPixel-Regular", "", "", "", "", "", "",
	"This Font Software is licensed under the SIL Open Font License, Version 1.1.", "https://openfontlicense.org",
};
tables["name"] = Make( b =>
{
	var recs = Enumerable.Range( 0, names.Length ).Where( k => names[k].Length > 0 ).ToList();
	var str = new MemoryStream(); var off = new List<(int id, int o, int l)>();
	foreach ( var k in recs ) { var bytes = Encoding.BigEndianUnicode.GetBytes( names[k] ); off.Add( (k, (int)str.Length, bytes.Length) ); str.Write( bytes ); }
	b.U16( 0 ); b.U16( (ushort)recs.Count ); b.U16( (ushort)( 6 + 12 * recs.Count ) );
	foreach ( var r in off ) { b.U16( 3 ); b.U16( 1 ); b.U16( 0x409 ); b.U16( (ushort)r.id ); b.U16( (ushort)r.l ); b.U16( (ushort)r.o ); }
	b.Bytes( str.ToArray() );
} );

// ── Файл ──
static uint Sum( byte[] d ) { uint s = 0; for ( int k = 0; k < d.Length; k += 4 ) { uint v = 0; for ( int j = 0; j < 4; j++ ) v = ( v << 8 ) | ( k + j < d.Length ? d[k + j] : 0u ); s += v; } return s; }
var outMs = new MemoryStream(); var o = new BE( outMs );
int nt = tables.Count; int pow = 1, lg = 0; while ( pow * 2 <= nt ) { pow *= 2; lg++; }
o.U32( 0x00010000 ); o.U16( (ushort)nt ); o.U16( (ushort)( pow * 16 ) ); o.U16( (ushort)lg ); o.U16( (ushort)( nt * 16 - pow * 16 ) );
int offset = 12 + 16 * nt; var headPos = 0;
var layout = new List<(string tag, byte[] d, int off)>();
foreach ( var (tag, d) in tables ) { layout.Add( (tag, d, offset) ); offset += ( d.Length + 3 ) & ~3; }
foreach ( var (tag, d, off) in layout ) { o.Bytes( Encoding.ASCII.GetBytes( tag ) ); o.U32( Sum( d ) ); o.U32( (uint)off ); o.U32( (uint)d.Length ); if ( tag == "head" ) headPos = off; }
foreach ( var (tag, d, off) in layout ) { o.Bytes( d ); while ( outMs.Length % 4 != 0 ) o.U8( 0 ); }
var font = outMs.ToArray();
uint adj = 0xB1B0AFBA - Sum( font );
font[headPos + 8] = (byte)( adj >> 24 ); font[headPos + 9] = (byte)( adj >> 16 ); font[headPos + 10] = (byte)( adj >> 8 ); font[headPos + 11] = (byte)adj;
File.WriteAllBytes( outPath, font );
Console.WriteLine( $"glyphs={numGlyphs} chars={codes.Count} maxPts={maxPts} bytes={font.Length}" );

class BE
{
	readonly Stream _s;
	public BE( Stream s ) => _s = s;
	public void U8( byte v ) => _s.WriteByte( v );
	public void U16( int v ) { _s.WriteByte( (byte)( v >> 8 ) ); _s.WriteByte( (byte)v ); }
	public void I16( short v ) => U16( (ushort)v );
	public void U32( uint v ) { U16( (int)( v >> 16 ) ); U16( (int)( v & 0xFFFF ) ); }
	public void I64( long v ) { U32( (uint)( v >> 32 ) ); U32( (uint)v ); }
	public void Bytes( byte[] b ) => _s.Write( b, 0, b.Length );
}
