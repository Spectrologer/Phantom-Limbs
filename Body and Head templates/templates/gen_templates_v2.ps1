param(
  [string]$Vanilla = "C:\Users\Admin\Downloads\Game art source - RimWorld",
  [string]$Out = "C:\Users\Admin\Desktop\Phantom Limbs Projectors\Body and Head templates\Templates v2"
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$cs = @'
using System; using System.IO; using System.Drawing; using System.Drawing.Imaging; using System.Drawing.Drawing2D; using System.Runtime.InteropServices;
public static class Tpl {
  public static Bitmap LoadAny(string path) {
    if (File.Exists(path)) {
      if (path.EndsWith(".psd", StringComparison.OrdinalIgnoreCase)) return LoadPsd(path);
      using (Bitmap b = new Bitmap(path)) { return new Bitmap(b); }
    }
    string alt = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? Path.ChangeExtension(path, ".psd") : Path.ChangeExtension(path, ".png");
    if (File.Exists(alt)) return LoadAny(alt);
    return null;
  }
  static int BE32(byte[] b, int o) { return (b[o]<<24)|(b[o+1]<<16)|(b[o+2]<<8)|b[o+3]; }
  static int BE16(byte[] b, int o) { return (b[o]<<8)|b[o+1]; }
  public static Bitmap LoadPsd(string path) {
    byte[] d = File.ReadAllBytes(path);
    if (d[0]!='8'||d[1]!='B'||d[2]!='P'||d[3]!='S') throw new Exception("not psd: " + path);
    int channels = BE16(d,12); int h = BE32(d,14); int w = BE32(d,18); int depth = BE16(d,22); int mode = BE16(d,24);
    if (depth != 8) throw new Exception("psd depth " + depth + ": " + path);
    int p = 26; p += 4 + BE32(d,p); p += 4 + BE32(d,p); p += 4 + BE32(d,p);
    int comp = BE16(d,p); p += 2;
    int n = w*h; byte[][] ch = new byte[channels][];
    if (comp == 0) { for (int c=0;c<channels;c++){ ch[c]=new byte[n]; Array.Copy(d,p,ch[c],0,n); p+=n; } }
    else if (comp == 1) {
      int[] counts = new int[channels*h]; for (int i=0;i<counts.Length;i++){ counts[i]=BE16(d,p); p+=2; }
      for (int c=0;c<channels;c++){ ch[c]=new byte[n]; int o=0;
        for (int y=0;y<h;y++){ int end = p + counts[c*h+y];
          while (p<end){ int hdr = (sbyte)d[p++];
            if (hdr>=0){ int len=hdr+1; Array.Copy(d,p,ch[c],o,len); p+=len; o+=len; }
            else if (hdr!=-128){ int len=1-hdr; byte v=d[p++]; for(int k=0;k<len;k++) ch[c][o++]=v; } } } }
    } else throw new Exception("psd compression " + comp + ": " + path);
    Bitmap bmp = new Bitmap(w,h,PixelFormat.Format32bppArgb);
    BitmapData bd = bmp.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
    byte[] px = new byte[bd.Stride*h];
    for (int y=0;y<h;y++) for (int x=0;x<w;x++){ int i=y*w+x; int q=y*bd.Stride+x*4; byte r,g,b,a;
      if (mode==1||channels<3){ r=g=b=ch[0][i]; a=(channels>1)?ch[1][i]:(byte)255; }
      else { r=ch[0][i]; g=ch[1][i]; b=ch[2][i]; a=(channels>3)?ch[3][i]:(byte)255; }
      px[q]=b; px[q+1]=g; px[q+2]=r; px[q+3]=a; }
    Marshal.Copy(px,0,bd.Scan0,px.Length); bmp.UnlockBits(bd); return bmp;
  }
  static void Draw(Graphics g, Bitmap src, int x, int y, int w, int h, float alpha, InterpolationMode mode) {
    GraphicsState st = g.Save();
    g.InterpolationMode = mode; g.PixelOffsetMode = PixelOffsetMode.Half;
    ImageAttributes ia = new ImageAttributes();
    ia.SetWrapMode(WrapMode.TileFlipXY);
    if (alpha < 1f) { ColorMatrix cm = new ColorMatrix(); cm.Matrix33 = alpha; ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap); }
    g.DrawImage(src, new Rectangle(x,y,w,h), 0,0,src.Width,src.Height, GraphicsUnit.Pixel, ia);
    g.Restore(st);
  }
  public static void DrawNearest(Graphics g, Bitmap src, int x, int y, int w, int h, float alpha) { Draw(g, src, x, y, w, h, alpha, InterpolationMode.NearestNeighbor); }
  public static void DrawSmooth(Graphics g, Bitmap src, int x, int y, int w, int h, float alpha) { Draw(g, src, x, y, w, h, alpha, InterpolationMode.HighQualityBicubic); }
}
'@
Add-Type -TypeDefinition $cs -ReferencedAssemblies System.Drawing

# ---------- constants (4x pixels) ----------
$SCALE = 4; $CELL = 1024
$COLX = @(972, 2028, 3084); $REFX = @(4220, 5276, 6332)
$ROW0 = 400; $ROWP = 1320
$TILE_UNITS = 1.5   # a pawn body/head texture spans 1.5 world units = one 1024 cell
$HEAD_DY = [int][math]::Round(0.34 * $CELL / $TILE_UNITS)   # 232
$HEAD_DX = @{ Male = 0.04; Female = 0.10; Thin = 0.09; Hulk = 0.10; Fat = 0.09 }
$HEAD_FOR = @{ Male = 'Male'; Female = 'Female'; Thin = 'Male'; Hulk = 'Male'; Fat = 'Male' }
$FACINGS = @('south','east','north')

$fTitle = New-Object System.Drawing.Font 'Segoe UI', 60, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$fHead  = New-Object System.Drawing.Font 'Segoe UI', 40, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$fBody  = New-Object System.Drawing.Font 'Segoe UI', 31, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$fCell  = New-Object System.Drawing.Font 'Segoe UI', 42, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$fCap   = New-Object System.Drawing.Font 'Segoe UI', 29, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$fMono  = New-Object System.Drawing.Font 'Consolas', 31, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$bText  = [System.Drawing.Brushes]::Black
$bGrey  = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,90,90,90))
$bRed   = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,200,0,0))
$bRefBg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,235,235,235))
$bDark  = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,58,63,71))
$pFrame = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,150,150,150)), 4
$pTile  = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,230,150,0)), 4
$pTile.DashStyle = [System.Drawing.Drawing2D.DashStyle]::Dash

$STUFF = [ordered]@{ wood=@(133,97,67); steel=@(105,105,105); plasteel=@(160,178,181); gold=@(255,235,122); jade=@(85,118,69); silver=@(180,173,150); uranium=@(100,100,100); cloth=@(162,157,152) }

$texCache = @{}
function Get-Tex([string]$rel) {
  if ($texCache.ContainsKey($rel)) { return $texCache[$rel] }
  $p = Join-Path $Vanilla ($rel + '.png')
  $b = [Tpl]::LoadAny($p)
  if ($b -eq $null) { Write-Warning "missing vanilla: $rel" }
  $texCache[$rel] = $b; return $b
}

# ---------- dummies ----------
function New-BodyDummy([string]$body, [string]$facing) {
  $bmp = New-Object System.Drawing.Bitmap $CELL, $CELL
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $b = Get-Tex "Things/Pawn/Humanlike/Bodies/Naked_${body}_$facing"
  $h = Get-Tex ("Things/Pawn/Humanlike/Heads/" + $HEAD_FOR[$body] + "/" + $HEAD_FOR[$body] + "_Average_Normal_$facing")
  if ($b) { [Tpl]::DrawNearest($g, $b, 0, 0, $CELL, $CELL, 1.0) }
  $dx = 0; if ($facing -eq 'east') { $dx = [int][math]::Round($HEAD_DX[$body] * $CELL / $TILE_UNITS) }
  if ($h) { [Tpl]::DrawNearest($g, $h, $dx, -$HEAD_DY, $CELL, $CELL, 1.0) }
  $g.Dispose(); return $bmp
}
function New-HeadDummy([string]$facing) {
  $bmp = New-Object System.Drawing.Bitmap $CELL, $CELL
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $b = Get-Tex "Things/Pawn/Humanlike/Bodies/Naked_Male_$facing"
  $h = Get-Tex "Things/Pawn/Humanlike/Heads/Male/Male_Average_Normal_$facing"
  $dx = 0; if ($facing -eq 'east') { $dx = [int][math]::Round($HEAD_DX['Male'] * $CELL / $TILE_UNITS) }
  if ($b) { [Tpl]::DrawNearest($g, $b, -$dx, $HEAD_DY, $CELL, $CELL, 1.0) }
  if ($h) { [Tpl]::DrawNearest($g, $h, 0, 0, $CELL, $CELL, 1.0) }
  $g.Dispose(); return $bmp
}

# ---------- layer renderer ----------
function Render-Layers($g, [int]$x, [int]$y, $layers) {
  foreach ($L in $layers) {
    $alpha = 1.0; if ($L.ContainsKey('alpha')) { $alpha = [float]$L.alpha }
    switch ($L.kind) {
      'dummyBody' { $d = New-BodyDummy $L.body $L.facing; [Tpl]::DrawSmooth($g, $d, $x, $y, $CELL, $CELL, $alpha); $d.Dispose() }
      'dummyHead' { $d = New-HeadDummy $L.facing; [Tpl]::DrawSmooth($g, $d, $x, $y, $CELL, $CELL, $alpha); $d.Dispose() }
      'tex' {
        $t = Get-Tex $L.path
        if ($t -eq $null) { break }
        $w = $CELL; $h = $CELL; $ox = 0; $oy = 0
        if ($L.ContainsKey('at') -and $L.at -eq 'head') { $oy = -$HEAD_DY; if ($L.facing -eq 'east') { $ox = [int][math]::Round($HEAD_DX[$L.body] * $CELL / $TILE_UNITS) } }
        [Tpl]::DrawNearest($g, $t, $x + $ox, $y + $oy, $w, $h, $alpha)
      }
      'text' {
        $fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
        $fi = New-Object System.Drawing.Font 'Segoe UI', 36, ([System.Drawing.FontStyle]::Italic), ([System.Drawing.GraphicsUnit]::Pixel)
        $br = $bGrey; if ($L.ContainsKey('light') -and $L.light) { $br = [System.Drawing.Brushes]::LightGray }
        $g.DrawString($L.text, $fi, $br, (New-Object System.Drawing.RectangleF $x, $y, $CELL, $CELL), $fmt)
      }
      'tile' {
        $s = [int][math]::Round($CELL / [double]$L.drawSize); $o = [int](($CELL - $s)/2)
        if ($s -le $CELL) { $g.DrawRectangle($pTile, $x + $o, $y + $o, $s, $s) }
        else {
          # drawSize below 1: the whole frame is smaller than a tile, say so in the corner
          $fi = New-Object System.Drawing.Font 'Segoe UI', 30, ([System.Drawing.FontStyle]::Italic), ([System.Drawing.GraphicsUnit]::Pixel)
          $br = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,230,150,0))
          $g.DrawString(("whole frame = " + $L.drawSize + " of a map tile"), $fi, $br, $x + 16, $y + $CELL - 52)
        }
      }
    }
  }
}

function Draw-Bg($g, [int]$x, [int]$y, [string]$bg) {
  switch ($bg) {
    'white'   { $g.FillRectangle([System.Drawing.Brushes]::White, $x, $y, $CELL, $CELL) }
    'ref'     { $g.FillRectangle($bRefBg, $x, $y, $CELL, $CELL) }
    'dark'    { $g.FillRectangle($bDark, $x, $y, $CELL, $CELL) }
    'checker' {
      $c1 = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,72,72,72))
      $c2 = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255,88,88,88))
      for ($j=0; $j -lt 16; $j++) { for ($i=0; $i -lt 16; $i++) { $br = $c1; if ((($i+$j) % 2) -eq 1) { $br = $c2 }; $g.FillRectangle($br, $x + $i*64, $y + $j*64, 64, 64) } }
    }
  }
}

function Fit-Caption($g, [string]$text) {
  # keep the tail of a long path so the caption stays inside the 1024 px frame
  $max = $CELL - 8
  if ($g.MeasureString($text, $fCap).Width -le $max) { return $text }
  $m = [regex]::Match($text, '^(.*?)((?:[A-Za-z0-9_]+/)+)([A-Za-z0-9_]+)(.*)$')
  if (-not $m.Success) { return $text }
  $pre = $m.Groups[1].Value; $segs = $m.Groups[2].Value.TrimEnd('/') -split '/'; $leaf = $m.Groups[3].Value; $post = $m.Groups[4].Value
  for ($k = 1; $k -le $segs.Count; $k++) {
    $t = $pre + '.../' + (($segs[$k..($segs.Count-1)]) -join '/') + '/' + $leaf + $post
    if ($k -eq $segs.Count) { $t = $pre + '.../' + $leaf + $post }
    if ($g.MeasureString($t, $fCap).Width -le $max) { return $t }
  }
  return $pre + '.../' + $leaf + $post
}

function Draw-Wrapped($g, [string]$text, $font, $brush, [int]$x, [int]$y, [int]$w) {
  $size = $g.MeasureString($text, $font, $w)
  $g.DrawString($text, $font, $brush, (New-Object System.Drawing.RectangleF $x, $y, $w, ($size.Height + 4)))
  return [int]($y + $size.Height + 6)
}

# ---------- sheet builder ----------
function Build-Sheet($sheet) {
  $rows = ($sheet.cells | ForEach-Object { $_.row } | Measure-Object -Maximum).Maximum + 1
  $usedRef = 0; foreach ($r in $sheet.refs) { if (($r.col + 1) -gt $usedRef) { $usedRef = $r.col + 1 } }
  $width = $COLX[2] + $CELL + 80
  if ($usedRef -gt 0) { $width = $REFX[$usedRef-1] + $CELL + 80 }
  $height = $ROW0 + $rows * $ROWP + 40
  if ($height -lt 2100) { $height = 2100 }
  $bmp = New-Object System.Drawing.Bitmap $width, $height
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear([System.Drawing.Color]::White)
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAlias
  $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias

  # ---- left panel ----
  $px = 60; $pw = 850; $y = 40
  $g.DrawString($sheet.title, $fTitle, $bText, $px, $y); $y += 90
  $g.DrawString('RETURN AS', $fHead, $bText, $px, $y); $y += 56
  $y = Draw-Wrapped $g $sheet.file $fMono $bText $px $y $pw
  if ($sheet.tint) { $y = Draw-Wrapped $g ($sheet.file -replace '\.png$', '_tint.png') $fMono $bRed $px $y $pw }
  $y += 10
  $g.DrawString('THIS SHEET IS 4x', $fHead, $bText, $px, $y); $y += 56
  $y = Draw-Wrapped $g ("One frame is 1024 px and ships at " + $sheet.ship + " px. Draw at this size. Export at the same canvas size, transparent background, nothing moved. Vanilla images are nearest-neighbour blow-ups, so they show the true pixel grid.") $fBody $bText $px $y $pw
  $y += 10
  $g.DrawString('DRAW', $fHead, $bText, $px, $y); $y += 56
  foreach ($line in $sheet.rules) { $y = Draw-Wrapped $g $line $fBody $bText $px $y $pw }
  $y = Draw-Wrapped $g 'Shaded tiles on the right are vanilla style reference. They are never cut.' $fBody $bText $px $y $pw
  $y += 10
  if ($sheet.tint) {
    $g.DrawString('TINT MAP (second export)', $fHead, $bText, $px, $y); $y += 56
    $g.DrawString('RED = keeps its painted colour', $fHead, $bRed, $px, $y); $y += 56
    $y = Draw-Wrapped $g 'Copy the finished art. Paint pure red (255,0,0) over every part that must NOT take the stuff colour (gold, jade, straps, gems). Run the red 1-2 px past those edges. Export the copy as the _tint file.' $fBody $bText $px $y $pw
    $y = Draw-Wrapped $g 'Everything not red takes the stuff colour: tinted pixel = your pixel x stuff colour. Paint those parts light grey; painted hues there turn muddy. Black stays black.' $fBody $bText $px $y $pw
    $y = Draw-Wrapped $g ("Stuff here: " + $sheet.stuff + ".") $fBody $bText $px $y $pw
    $y += 6
    $g.DrawString('your grey x stuff colour', $fCap, $bGrey, $px, $y); $y += 40
    $greys = @(230, 190, 150, 110, 70)
    $lx = $px + 150
    for ($i=0; $i -lt 5; $i++) { $g.DrawString(([string]$greys[$i]), $fCap, $bGrey, $lx + $i*90 + 10, $y) }
    $y += 36
    foreach ($k in $sheet.stuffKeys) {
      $c = $STUFF[$k]; $g.DrawString($k, $fCap, $bGrey, $px, $y + 4)
      for ($i=0; $i -lt 5; $i++) {
        $f = $greys[$i] / 255.0
        $br = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, [int]($c[0]*$f), [int]($c[1]*$f), [int]($c[2]*$f)))
        $g.FillRectangle($br, $lx + $i*90, $y, 86, 40); $br.Dispose()
      }
      $y += 44
    }
  } else {
    $g.DrawString('NO TINT MAP', $fHead, $bText, $px, $y); $y += 56
    $y = Draw-Wrapped $g $sheet.noTintNote $fBody $bText $px $y $pw
  }

  # ---- cells ----
  foreach ($c in $sheet.cells) {
    $x = $COLX[$c.col]; $cy = $ROW0 + $c.row * $ROWP
    $g.DrawString($c.name, $fCell, $bText, $x, $cy - 170)
    $ly = $cy - 118
    foreach ($line in $c.lines) { $g.DrawString((Fit-Caption $g $line), $fCap, $bGrey, $x, $ly); $ly += 36 }
    Draw-Bg $g $x $cy $c.bg
    $st = $g.Save(); $g.SetClip((New-Object System.Drawing.Rectangle $x, $cy, $CELL, $CELL))
    Render-Layers $g $x $cy $c.guide
    $g.Restore($st)
    $g.DrawRectangle($pFrame, $x, $cy, $CELL, $CELL)
  }
  # ---- refs ----
  foreach ($r in $sheet.refs) {
    $x = $REFX[$r.col]; $cy = $ROW0 + $r.row * $ROWP
    $g.DrawString(('ref: ' + $r.name), $fCell, $bText, $x, $cy - 170)
    $ly = $cy - 118
    foreach ($line in @($r.caption, 'style reference, not cut')) { $g.DrawString($line, $fCap, $bGrey, $x, $ly); $ly += 36 }
    $bg = 'ref'; if ($r.ContainsKey('bg')) { $bg = $r.bg }
    Draw-Bg $g $x $cy $bg
    $st = $g.Save(); $g.SetClip((New-Object System.Drawing.Rectangle $x, $cy, $CELL, $CELL))
    Render-Layers $g $x $cy $r.layers
    $g.Restore($st)
    $g.DrawRectangle($pFrame, $x, $cy, $CELL, $CELL)
  }
  $g.Dispose()
  $path = Join-Path $Out $sheet.file
  $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
  Write-Output ("wrote " + $sheet.file + "  " + $width + "x" + $height)
}

# ---------- sheet definitions ----------
$sheets = @()
$manifest = [ordered]@{ scale = $SCALE; cell = $CELL; note = 'origins are top-left corners in 4x pixels; art tiles are 1024 px and ship at the size given per sheet'; tint_rule = 'in a _tint file, painted red = keeps its painted colour (black in the mask); every other art pixel takes the stuff colour (red in the mask)'; sheets = [ordered]@{} }

function Add-Sheet($s) {
  $script:sheets += $s
  $m = [ordered]@{ file = $s.file; returns = @($s.file); tint = [bool]$s.tint; ship = $s.ship; empty_frame = $s.emptyFrame; cells = [ordered]@{} }
  if ($s.tint) { $m.returns += ($s.file -replace '\.png$', '_tint.png') }
  foreach ($c in $s.cells) {
    $e = [ordered]@{ x = $COLX[$c.col]; y = ($ROW0 + $c.row * $ROWP); target = $c.target }
    if ($c.ContainsKey('also')) { $e.also = $c.also }
    if ($c.ContainsKey('def')) { $e.def = $c.def }
    if ($c.ContainsKey('note')) { $e.note = $c.note }
    $m.cells[$c.name] = $e
  }
  $script:manifest.sheets[$s.id] = $m
}

$wornRules = @(
  'Draw in the white frames over the faint grey dummy. It is the vanilla naked body plus head at true size and position, so your art lands where the game draws it.',
  'South faces the viewer, east faces right, north is the back. West is east mirrored by the game.',
  'An empty frame means no graphic for that facing; the cut writes a transparent file for it.'
)

# --- T01 Helmet ---
$cells = @(); $refs = @()
for ($i=0; $i -lt 3; $i++) { $f = $FACINGS[$i]
  $cells += @{ name="PhantomHelmet_$f"; col=$i; row=0; bg='white'; target="Things/Pawn/Humanlike/Apparel/PhantomHelmet/PhantomHelmet_$f"; lines=@("helmet, $f", "art -> Things/Pawn/Humanlike/Apparel/PhantomHelmet/PhantomHelmet_$f", "tint -> PhantomHelmet_${f}m"); guide=@(@{kind='dummyHead'; facing=$f; alpha=0.3}) }
}
$cells[0].also = @('Things/Item/PhantomLimbs/PhantomHelmet', 'Things/Item/PhantomLimbs/PhantomHelmet_m'); $cells[0].note = 'south also becomes the ground icon'
$cells[0].lines[0] = 'helmet, south (also the ground icon)'
$refs += @{ name='SimpleHelmet'; col=0; row=0; caption='vanilla, south, on the head dummy'; layers=@(@{kind='dummyHead'; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/SimpleHelmet/SimpleHelmet_south'}) }
$refs += @{ name='AdvancedHelmet'; col=1; row=0; caption='vanilla, south, on the head dummy'; layers=@(@{kind='dummyHead'; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/AdvancedHelmet/AdvancedHelmet_south'}) }
$refs += @{ name='PsychicFoilHelmet'; col=2; row=0; caption='vanilla, south, on the head dummy'; layers=@(@{kind='dummyHead'; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/PsychicFoilHelmet/PsychicFoilHelmet_south'}) }
Add-Sheet @{ id='T01_Helmet'; file='T01_Helmet.png'; title='T01 Phantom helmet (4x)'; ship=256; tint=$true; stuff='wood or metal, plus jade and gold'; stuffKeys=@('wood','steel','plasteel','gold','silver','uranium'); emptyFrame='no graphic for that facing'; rules=$wornRules; cells=$cells; refs=$refs }

# --- T02 Mask ---
$cells = @(); $refs = @()
for ($i=0; $i -lt 3; $i++) { $f = $FACINGS[$i]
  $cells += @{ name="PhantomMask_$f"; col=$i; row=0; bg='white'; target="Things/Pawn/Humanlike/Apparel/PhantomMask/PhantomMask_$f"; lines=@("mask, $f", "art -> Things/Pawn/Humanlike/Apparel/PhantomMask/PhantomMask_$f", "no tint map"); guide=@(@{kind='dummyHead'; facing=$f; alpha=0.3}) }
}
$cells[0].also = @('Things/Item/PhantomLimbs/PhantomMask'); $cells[0].note = 'south also becomes the ground icon'; $cells[0].lines[0] = 'mask, south (also the ground icon)'
$refs += @{ name='WarMask'; col=0; row=0; caption='vanilla, south, on the head dummy'; layers=@(@{kind='dummyHead'; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/WarMask/WarMask_south'}) }
$refs += @{ name='ClothMask'; col=1; row=0; caption='vanilla, south, on the head dummy'; layers=@(@{kind='dummyHead'; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/ClothMask/ClothMask_south'}) }
$refs += @{ name='Veil'; col=2; row=0; caption='vanilla, south, on the head dummy'; layers=@(@{kind='dummyHead'; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/Veil/Veil_south'}) }
Add-Sheet @{ id='T02_Mask'; file='T02_Mask.png'; title='T02 Phantom mask (4x)'; ship=256; tint=$false; noTintNote='The mask is never tinted: wood or cloth stuff changes stats only. What you paint is what shows. One export.'; emptyFrame='no graphic for that facing'; rules=$wornRules; cells=$cells; refs=$refs }

# --- T03..T07 Body cage per body type ---
$bodies = @('Male','Female','Thin','Hulk','Fat'); $n = 3
foreach ($body in $bodies) {
  $cells = @(); $refs = @()
  for ($i=0; $i -lt 3; $i++) { $f = $FACINGS[$i]
    $cells += @{ name="PhantomBodyCage_${body}_$f"; col=$i; row=0; bg='white'; target="Things/Pawn/Humanlike/Apparel/PhantomBodyCage/PhantomBodyCage_${body}_$f"; lines=@("$body, $f", "art -> Things/Pawn/Humanlike/Apparel/PhantomBodyCage/PhantomBodyCage_${body}_$f", "tint -> PhantomBodyCage_${body}_${f}m"); guide=@(@{kind='dummyBody'; body=$body; facing=$f; alpha=0.3}) }
  }
  if ($body -eq 'Thin') { $cells[0].also = @('Things/Item/PhantomLimbs/PhantomBodyCage', 'Things/Item/PhantomLimbs/PhantomBodyCage_m'); $cells[0].note = 'Thin south also becomes the ground icon'; $cells[0].lines[0] = 'Thin, south (also the ground icon)' }
  $lb = $body.ToLower()
  $refs += @{ name='PlateArmor'; col=0; row=0; caption="vanilla, $body south"; layers=@(@{kind='dummyBody'; body=$body; facing='south'; alpha=0.3}, @{kind='tex'; path="Things/Pawn/Humanlike/Apparel/PlateArmor/PlateArmor_${lb}_south"}) }
  $refs += @{ name='PowerArmor'; col=1; row=0; caption="vanilla, $body south"; layers=@(@{kind='dummyBody'; body=$body; facing='south'; alpha=0.3}, @{kind='tex'; path="Things/Pawn/Humanlike/Apparel/PowerArmor/PowerArmor_${body}_south"}) }
  $refs += @{ name='ReconArmor'; col=2; row=0; caption="vanilla, $body south"; layers=@(@{kind='dummyBody'; body=$body; facing='south'; alpha=0.3}, @{kind='tex'; path="Things/Pawn/Humanlike/Apparel/ReconArmor/ReconArmor_${body}_south"}) }
  $id = "T0${n}_BodyCage_$body"
  Add-Sheet @{ id=$id; file="$id.png"; title="T0$n Body cage, $body (4x)"; ship=256; tint=$true; stuff='metal'; stuffKeys=@('steel','plasteel','gold','silver','uranium'); emptyFrame='no graphic for that facing'; rules=$wornRules; cells=$cells; refs=$refs }
  $n++
}

# --- T08..T12 Psy projector per body type ---
$n = 8
foreach ($body in $bodies) {
  $cells = @(); $refs = @()
  for ($i=0; $i -lt 3; $i++) { $f = $FACINGS[$i]
    $cells += @{ name="PsyProjector_${body}_$f"; col=$i; row=0; bg='white'; target="Things/Pawn/Humanlike/Apparel/PsyProjector/PsyProjector_${body}_$f"; lines=@("$body, $f", "art -> Things/Pawn/Humanlike/Apparel/PsyProjector/PsyProjector_${body}_$f", "no tint map"); guide=@(@{kind='dummyBody'; body=$body; facing=$f; alpha=0.3}) }
  }
  if ($body -eq 'Thin') { $cells[0].also = @('Things/Item/PhantomLimbs/PsyProjector'); $cells[0].note = 'Thin south also becomes the ground icon'; $cells[0].lines[0] = 'Thin, south (also the ground icon)' }
  $refs += @{ name='PsychicFoilHelmet'; col=0; row=0; caption="vanilla headgear at head height, $body south"; layers=@(@{kind='dummyBody'; body=$body; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/PsychicFoilHelmet/PsychicFoilHelmet_south'; at='head'; body=$body; facing='south'}) }
  $refs += @{ name='TribalHeaddress'; col=1; row=0; caption="vanilla headgear at head height, $body south"; layers=@(@{kind='dummyBody'; body=$body; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/TribalHeaddress/TribalHeaddress_south'; at='head'; body=$body; facing='south'}) }
  $refs += @{ name='Tuque'; col=2; row=0; caption="vanilla headgear at head height, $body south"; layers=@(@{kind='dummyBody'; body=$body; facing='south'; alpha=0.3}, @{kind='tex'; path='Things/Pawn/Humanlike/Apparel/Tuque/Tuque_south'; at='head'; body=$body; facing='south'}) }
  $id = "T${n}_PsyProjector_$body"; if ($n -lt 10) { $id = "T0${n}_PsyProjector_$body" }
  $tt = $id.Substring(0,3)
  Add-Sheet @{ id=$id; file="$id.png"; title="$tt Psy projector, $body (4x)"; ship=256; tint=$false; noTintNote='The projector is drawn over the body at head layer for every body type and is never tinted. What you paint is what shows. One export.'; emptyFrame='no graphic for that facing'; rules=($wornRules + @('The frame is the whole body: the projector sits on the head, so use the head of the dummy for placement.')); cells=$cells; refs=$refs }
  $n++
}

$itemRules = @(
  'Draw in the frames. The faint image is a vanilla stand-in at true size; the orange dashed square is one map tile at the drawSize in the def (below drawSize 1 the whole frame is smaller than a tile, and the corner says so). Fill the frame the way vanilla does.',
  'Weapons: blade or barrel points up-right (bottom-left to top-right), the vanilla convention. The game rotates the sprite when held.',
  'An empty frame keeps the current graphic.'
)

# --- T13 Psychic melee ---
$melee = @(
  @{ name='PsychicIkwa';      def='PLP_PsychicIkwa: psychic ikwa';            guide='Things/Item/Equipment/WeaponMelee/Ikwa';     col=0; row=0 },
  @{ name='PsychicHammer';    def='PLP_PsychicMace: psychic hammer';          guide='Things/Item/Equipment/WeaponMelee/Mace';     col=1; row=0 },
  @{ name='PsychicAxe';       def='PLP_PsychicGladius: psychic axe';          guide='Things/Item/Equipment/WeaponMelee/BreachAxe'; col=2; row=0 },
  @{ name='PsychicMonosword'; def='PLP_PsychicMonosword: psychic monosword';  guide='Things/Item/Equipment/WeaponMelee/Longsword'; col=0; row=1 },
  @{ name='PsychicDoghammer'; def='PLP_PsychicZeushammer: psychic doghammer'; guide='Things/Item/Equipment/WeaponMelee/Club';     col=1; row=1 }
)
$cells = @(); foreach ($m in $melee) {
  $cells += @{ name=$m.name; col=$m.col; row=$m.row; bg='white'; def=($m.def -split ':')[0]; target="Things/Item/PhantomLimbs/Weapons/$($m.name)"; lines=@($m.def, "-> Things/Item/PhantomLimbs/Weapons/$($m.name)  256 px, drawSize 1.0", ("guide: vanilla " + ($m.guide -split '/')[-1] + ", faint")); guide=@(@{kind='tex'; path=$m.guide; alpha=0.3}, @{kind='tile'; drawSize=1.0}) }
}
$refs = @(
  @{ name='Ikwa'; col=0; row=0; caption='vanilla melee, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponMelee/Ikwa'}) },
  @{ name='Mace'; col=1; row=0; caption='vanilla melee, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponMelee/Mace'}) },
  @{ name='Gladius'; col=2; row=0; caption='vanilla melee, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponMelee/Gladius'}) },
  @{ name='Longsword'; col=0; row=1; caption='vanilla melee, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponMelee/Longsword'}) },
  @{ name='Club'; col=1; row=1; caption='vanilla melee, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponMelee/Club'}) },
  @{ name='BreachAxe'; col=2; row=1; caption='vanilla melee, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponMelee/BreachAxe'}) }
)
Add-Sheet @{ id='T13_PsychicMelee'; file='T13_PsychicMelee.png'; title='T13 Psychic melee weapons (4x)'; ship=256; tint=$false; noTintNote='Manifested weapons are never tinted or stuffed. One export.'; emptyFrame='keep current graphic'; rules=($itemRules + @('Each weapon has its own file already, so every frame maps to one def.')); cells=$cells; refs=$refs }

# --- T14 Finger guns ---
$fingers = @(
  @{ name='FingerPistol';  def='PLP_FingerPistol: finger gun';           size=1.125; guide='Things/Item/Equipment/WeaponRanged/Revolver';      col=0; row=0; note='' },
  @{ name='FingerSmg';     def='PLP_FingerSmg: finger gun (burst)';      size=1.125; guide='Things/Item/Equipment/WeaponRanged/MachinePistol'; col=1; row=0; note='now shares FingerPistol art; a filled frame gets its own file and the def is repointed' },
  @{ name='FingerShotgun'; def='PLP_FingerShotgun: finger gun (shot)';   size=1.125; guide='Things/Item/Equipment/WeaponRanged/Shotgun';       col=2; row=0; note='now shares FingerPistol art; a filled frame gets its own file and the def is repointed' },
  @{ name='FingerSniper';  def='PLP_FingerSniper: finger gun (charged)'; size=1.01;  guide='Things/Item/Equipment/WeaponRanged/SniperRifle';   col=0; row=1; note='' },
  @{ name='FingerMinigun'; def='PLP_FingerMinigun: finger gun (storm)';  size=1.01;  guide='Things/Item/Equipment/WeaponRanged/Minigun';       col=1; row=1; note='' }
)
$cells = @(); foreach ($m in $fingers) {
  $lines = @($m.def, "-> Things/Item/PhantomLimbs/Weapons/$($m.name)  256 px, drawSize $($m.size)", ("guide: vanilla " + ($m.guide -split '/')[-1] + ", faint"))
  if ($m.note -ne '') { $lines[2] = 'now shares FingerPistol art; fill to give it its own' }
  $c = @{ name=$m.name; col=$m.col; row=$m.row; bg='white'; def=($m.def -split ':')[0]; target="Things/Item/PhantomLimbs/Weapons/$($m.name)"; lines=$lines; guide=@(@{kind='tex'; path=$m.guide; alpha=0.3}, @{kind='tile'; drawSize=$m.size}) }
  if ($m.note -ne '') { $c.note = $m.note }
  $cells += $c
}
$refs = @(
  @{ name='Revolver'; col=0; row=0; caption='vanilla ranged, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponRanged/Revolver'}) },
  @{ name='MachinePistol'; col=1; row=0; caption='vanilla ranged, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponRanged/MachinePistol'}) },
  @{ name='Shotgun'; col=2; row=0; caption='vanilla ranged, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponRanged/Shotgun'}) },
  @{ name='SniperRifle'; col=0; row=1; caption='vanilla ranged, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponRanged/SniperRifle'}) },
  @{ name='Minigun'; col=1; row=1; caption='vanilla ranged, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponRanged/Minigun'}) },
  @{ name='ChargeRifle'; col=2; row=1; caption='vanilla ranged, 128 px'; layers=@(@{kind='tex'; path='Things/Item/Equipment/WeaponRanged/ChargeRifle'}) }
)
Add-Sheet @{ id='T14_FingerGuns'; file='T14_FingerGuns.png'; title='T14 Finger guns, all five (4x)'; ship=256; tint=$false; noTintNote='Manifested weapons are never tinted or stuffed. One export.'; emptyFrame='keep current graphic'; rules=($itemRules + @('Burst and shot currently reuse the finger gun file. Fill their frames to give them their own look; leave them empty to keep sharing.')); cells=$cells; refs=$refs }

# --- T15 Items ---
$items = @(
  @{ name='HandCannon_item';     def='PLP_HandCannon: hand cannon (prosthetic item)';  target='Things/Item/PhantomLimbs/HandCannon';       size=0.95; col=0; row=0 },
  @{ name='HandCannonBall_item'; def='PLP_HandCannonBall: hand cannon ball (stack)';   target='Things/Item/PhantomLimbs/HandCannonBall';   size=0.8;  col=1; row=0 },
  @{ name='JadeGauntlet_item';   def='PLP_JadeGauntlet: jade gauntlet (prosthetic item)'; target='Things/Item/PhantomLimbs/JadeGauntletItem'; size=0.95; col=2; row=0 },
  @{ name='PsyProjector_item';   def='PLP_Projector: psy projector (ground icon)';     target='Things/Item/PhantomLimbs/PsyProjector';     size=1.3;  col=0; row=1 }
)
$cells = @(); foreach ($m in $items) {
  $cells += @{ name=$m.name; col=$m.col; row=$m.row; bg='white'; def=($m.def -split ':')[0]; target=$m.target; lines=@($m.def, "-> $($m.target)  256 px, drawSize $($m.size)", 'ground item, no stand-in'); guide=@(@{kind='tile'; drawSize=$m.size}) }
}
$cells[3].note = 'if T10 Thin south is filled it overrides this frame (Thin south also becomes the ground icon)'
$cells[3].lines[2] = 'T10 Thin south overrides this frame if filled'
$refs = @(
  @{ name='Jade'; col=0; row=0; caption='vanilla resource, 64 px'; layers=@(@{kind='tex'; path='Things/Item/Resource/Jade/Jade_a'}) },
  @{ name='Gold'; col=1; row=0; caption='vanilla resource, 64 px'; layers=@(@{kind='tex'; path='Things/Item/Resource/Gold/Gold_a'}) },
  @{ name='WoodLog'; col=2; row=0; caption='vanilla resource, 64 px'; layers=@(@{kind='tex'; path='Things/Item/Resource/WoodLog/WoodLog_a'}) },
  @{ name='HealthItem'; col=0; row=1; caption='vanilla prosthetic item icon'; layers=@(@{kind='tex'; path='Things/Item/Health/HealthItem'}) },
  @{ name='Cloth'; col=1; row=1; caption='vanilla resource, 64 px'; layers=@(@{kind='tex'; path='Things/Item/Resource/Cloth/Cloth_a'}) }
)
Add-Sheet @{ id='T15_Items'; file='T15_Items.png'; title='T15 Ground items (4x)'; ship=256; tint=$false; noTintNote='These items show exactly as painted. The projector is forced white in the def even though it is stuffed. One export.'; emptyFrame='keep current graphic'; rules=@('Draw in the frames. The orange dashed square is one map tile at the drawSize in the def; below drawSize 1 the whole frame is smaller than a tile and the corner says so. Vanilla items fill most of the frame with a soft shadow underneath.', 'Helmet, mask, body cage and projector ground icons come from their worn sheets (south or Thin south), not from here.', 'An empty frame keeps the current graphic.'); cells=$cells; refs=$refs }

$projRules = @(
  'Draw the projectile pointing straight up; the game rotates it to the flight direction. The orange dashed square is one map tile at the drawSize in the def; below drawSize 1 the whole frame is smaller than a tile and the corner says so.',
  'The faint image is the vanilla projectile the def uses right now, at true size.',
  'Vanilla projectiles are white with soft alpha; the mod tints them purple in the def. A filled frame is used as painted and the def tint is removed.',
  'An empty frame keeps the current graphic.'
)
# --- T16 Finger projectiles ---
$fp = @(
  @{ name='FingerBolt';  def='PLP_Bullet_Finger: finger gun bolt (pistol, burst)'; size=1.0; guide='Things/Projectile/Bullet_Small'; col=0; row=0 },
  @{ name='ChargedBolt'; def='PLP_Bullet_Sniper: charged finger bolt';           size=1.0; guide='Things/Projectile/Charge_Small'; col=1; row=0 },
  @{ name='ShotSpread';  def='PLP_Bullet_Shot: finger gun spread';               size=1.3; guide='Things/Projectile/Bullet_Small'; col=2; row=0 },
  @{ name='StormSpark';  def='PLP_Bullet_Spray: finger gun spark';               size=0.8; guide='Things/Projectile/Bullet_Small'; col=0; row=1 }
)
$cells = @(); foreach ($m in $fp) {
  $cells += @{ name=$m.name; col=$m.col; row=$m.row; bg='checker'; def=($m.def -split ':')[0]; target="Things/Projectile/PhantomLimbs/$($m.name)"; lines=@($m.def, "-> Things/Projectile/PhantomLimbs/$($m.name)  128 px, drawSize $($m.size)", ("now: vanilla " + ($m.guide -split '/')[-1] + " tinted (170,120,255)")); guide=@(@{kind='tex'; path=$m.guide; alpha=0.35}, @{kind='tile'; drawSize=$m.size}); note='def now points at a vanilla texture with a colour tint; on cut repoint texPath and drop the colour' }
}
$refs = @(
  @{ name='Bullet_Small'; col=0; row=0; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Bullet_Small'}) },
  @{ name='Charge_Small'; col=1; row=0; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Charge_Small'}) },
  @{ name='Bullet_Shotgun'; col=2; row=0; bg='checker'; caption='vanilla shot round, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Bullet_Shotgun'}) },
  @{ name='Spark'; col=0; row=1; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Spark'}) },
  @{ name='Bullet_Big'; col=1; row=1; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Bullet_Big'}) }
)
Add-Sheet @{ id='T16_FingerProjectiles'; file='T16_FingerProjectiles.png'; title='T16 Finger gun projectiles (4x)'; ship=128; tint=$false; noTintNote='Painted projectiles are used as painted. One export.'; emptyFrame='keep current graphic'; rules=$projRules; cells=$cells; refs=$refs }

# --- T17 Heavy projectiles ---
$hp = @(
  @{ name='SomaGrenade';    def='PLP_Proj_SomaGrenade: soma grenade';                 size=0.6; guide='Things/Projectile/Grenade';     col=0; row=0; now='now: HandCannonBall tinted (255,230,120); guide: Grenade'; note='def now reuses HandCannonBall with a colour tint; on cut repoint texPath and drop the colour' },
  @{ name='JenoCannonShot'; def='PLP_Proj_JenoCannon (+Three, +Five): jeno cannon shot'; size=0.6; guide='Things/Projectile/LauncherShot'; col=1; row=0; now='now: JadeGauntlet.png 64 px; guide: LauncherShot'; note='all three tier defs share PLP_Proj_JenoCannonBase; on cut repoint its texPath' },
  @{ name='HandCannonBall'; def='PLP_Proj_HandCannonBall: cannonball';                size=0.5; guide='Things/Projectile/Bullet_Thump'; col=2; row=0; now='now: own 50 px file; guide: Bullet_Thump'; note='replaces Things/Projectile/PhantomLimbs/HandCannonBall in place' }
)
$cells = @(); foreach ($m in $hp) {
  $cells += @{ name=$m.name; col=$m.col; row=$m.row; bg='checker'; def=($m.def -split ':')[0]; target="Things/Projectile/PhantomLimbs/$($m.name)"; lines=@($m.def, "-> Things/Projectile/PhantomLimbs/$($m.name)  128 px, drawSize $($m.size)", $m.now); guide=@(@{kind='tex'; path=$m.guide; alpha=0.35}, @{kind='tile'; drawSize=$m.size}); note=$m.note }
}
$refs = @(
  @{ name='Grenade'; col=0; row=0; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Grenade'}) },
  @{ name='LauncherShot'; col=1; row=0; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/LauncherShot'}) },
  @{ name='Bullet_Thump'; col=2; row=0; bg='checker'; caption='vanilla, 64 px'; layers=@(@{kind='tex'; path='Things/Projectile/Bullet_Thump'}) }
)
Add-Sheet @{ id='T17_HeavyProjectiles'; file='T17_HeavyProjectiles.png'; title='T17 Grenade, cannon shots (4x)'; ship=128; tint=$false; noTintNote='Painted projectiles are used as painted. One export.'; emptyFrame='keep current graphic'; rules=$projRules; cells=$cells; refs=$refs }

$iconRules = @(
  'Icons are drawn on the dark gizmo colour so you see them as the game shows them. Fill the square with a small margin, like vanilla. Bold shapes, no fine detail: they ship at 128 px and show at 75.',
  'The faint image is the vanilla icon the def borrows right now.',
  'An empty frame keeps the current icon.'
)
# --- T18 Ability icons ---
$ab = @(
  @{ name='Ability_ManifestMelee';  def='PLP_ManifestKnife: manifest melee weapon';  now='UI/Commands/Attack';     col=0; row=0 },
  @{ name='Ability_ManifestRanged'; def='PLP_ManifestFinger: manifest ranged weapon'; now='UI/Abilities/Stun';    col=1; row=0 },
  @{ name='Ability_JenoCannon';     def='PLP_JenoCannon: jeno cannon';                now='UI/Abilities/Flashstorm'; col=2; row=0 },
  @{ name='Ability_SomaGrenade';    def='PLP_SunGrenade: soma grenade';               now='UI/Commands/Attack';     col=0; row=1 },
  @{ name='Ability_FireHandCannon'; def='PLP_FireHandCannon: fire hand cannon';       now='UI/Commands/Attack';     col=1; row=1 }
)
$cells = @(); foreach ($m in $ab) {
  $guide = @(@{kind='tex'; path=$m.now; alpha=0.35})
  if ($m.now -like 'UI/Abilities/*') { $guide = @(@{kind='text'; text=("vanilla " + ($m.now -split '/')[-1] + " icon`n(Royalty, not in art source)"); light=$true}) }
  $cells += @{ name=$m.name; col=$m.col; row=$m.row; bg='dark'; def=($m.def -split ':')[0]; target="UI/Abilities/PhantomLimbs/$($m.name)"; lines=@($m.def, "-> UI/Abilities/PhantomLimbs/$($m.name)  128 px", "now: vanilla $($m.now)"); guide=$guide; note='on cut set iconPath in the AbilityDef' }
}
$refs = @(
  @{ name='Attack'; col=0; row=0; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/Attack'}) },
  @{ name='AcidSpray'; col=1; row=0; bg='dark'; caption='vanilla ability icon, 128 px'; layers=@(@{kind='tex'; path='UI/Abilities/AcidSpray'}) },
  @{ name='Detonate'; col=2; row=0; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/Detonate'}) },
  @{ name='SquadAttack'; col=0; row=1; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/SquadAttack'}) },
  @{ name='AttackMelee'; col=1; row=1; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/AttackMelee'}) }
)
Add-Sheet @{ id='T18_AbilityIcons'; file='T18_AbilityIcons.png'; title='T18 Ability icons (4x)'; ship=128; tint=$false; noTintNote='Icons are never tinted. One export.'; emptyFrame='keep current icon'; rules=$iconRules; cells=$cells; refs=$refs }

# --- T19 Focus icons ---
$fo = @(
  @{ name='Focus_None';     def='focus gizmo: no focus (set in code)'; now='UI/Commands/Halt';        col=0; row=0 },
  @{ name='Focus_Aiming';   def='PLP_FocusAiming: focused aiming';   now='UI/Commands/FireAtWill';  col=1; row=0 },
  @{ name='Focus_Reloads';  def='PLP_FocusReloads: focused reloads'; now='UI/Commands/AttackMelee'; col=2; row=0 },
  @{ name='Focus_Accuracy'; def='PLP_FocusAccuracy: focused accuracy'; now='UI/Commands/Attack';    col=0; row=1 },
  @{ name='Focus_Range';    def='PLP_FocusRange: focused range';     now='UI/Commands/Draft';       col=1; row=1 }
)
$cells = @(); foreach ($m in $fo) {
  $note = 'on cut set the iconPath in the projector hediff focus list'; if ($m.name -eq 'Focus_None') { $note = 'on cut change PhantomFocus.NoneIconPath in code and rebuild' }
  $cells += @{ name=$m.name; col=$m.col; row=$m.row; bg='dark'; def=($m.def -split ':')[0]; target="UI/Commands/PhantomLimbs/$($m.name)"; lines=@($m.def, "-> UI/Commands/PhantomLimbs/$($m.name)  128 px", "now: vanilla $($m.now)"); guide=@(@{kind='tex'; path=$m.now; alpha=0.35}); note=$note }
}
$refs = @(
  @{ name='Halt'; col=0; row=0; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/Halt'}) },
  @{ name='FireAtWill'; col=1; row=0; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/FireAtWill'}) },
  @{ name='HoldFire'; col=2; row=0; bg='dark'; caption='vanilla, the paired toggle'; layers=@(@{kind='tex'; path='UI/Commands/HoldFire'}) },
  @{ name='Draft'; col=0; row=1; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/Draft'}) },
  @{ name='Inspect'; col=1; row=1; bg='dark'; caption='vanilla command icon, 128 px'; layers=@(@{kind='tex'; path='UI/Commands/Inspect'}) }
)
Add-Sheet @{ id='T19_FocusIcons'; file='T19_FocusIcons.png'; title='T19 Focus gizmo icons (4x)'; ship=128; tint=$false; noTintNote='Icons are never tinted. One export.'; emptyFrame='keep current icon'; rules=$iconRules; cells=$cells; refs=$refs }

# ---------- run ----------
New-Item -ItemType Directory -Force $Out | Out-Null
foreach ($s in $sheets) { Build-Sheet $s }
$json = $manifest | ConvertTo-Json -Depth 8
[System.IO.File]::WriteAllText((Join-Path $Out 'templates_v2.json'), $json, (New-Object System.Text.UTF8Encoding $false))
Write-Output "wrote templates_v2.json"
