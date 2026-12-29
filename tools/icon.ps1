# Draws Assets\Dinamik.png and Dinamik.ico.
Add-Type -AssemblyName System.Drawing
$dir = "$PSScriptRoot\..\src\Dinamik\Assets"
function New-Png([int]$s) {
  $b = New-Object Drawing.Bitmap $s,$s; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'
  function Round($x,$y,$w,$h,$r){ $p=New-Object Drawing.Drawing2D.GraphicsPath; $d=2*$r; $p.AddArc($x,$y,$d,$d,180,90);$p.AddArc($x+$w-$d,$y,$d,$d,270,90);$p.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90);$p.AddArc($x,$y+$h-$d,$d,$d,90,90);$p.CloseFigure();$p }
  $rect = New-Object Drawing.RectangleF 0,0,$s,$s
  $grad = New-Object Drawing.Drawing2D.LinearGradientBrush $rect,([Drawing.Color]::FromArgb(255,255,140,66)),([Drawing.Color]::FromArgb(255,232,62,120)),45
  $g.FillPath($grad,(Round ($s*.03) ($s*.03) ($s*.94) ($s*.94) ($s*.24)))
  $g.FillPath([Drawing.Brushes]::Black,(Round ($s*.16) ($s*.35) ($s*.68) ($s*.30) ($s*.149)))
  $g.FillEllipse([Drawing.Brushes]::White,[single]($s*.64),[single]($s*.44),[single]($s*.12),[single]($s*.12))
  $m = New-Object IO.MemoryStream; $b.Save($m,[Drawing.Imaging.ImageFormat]::Png); ,$m.ToArray()
}
[IO.File]::WriteAllBytes("$dir\Dinamik.png",(New-Png 256))
$sizes = 16,20,24,32,48,64,256; $imgs = $sizes | ForEach-Object { ,(New-Png $_) }
$o = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $o
$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$sizes.Count); $off = 6+16*$sizes.Count
for($i=0;$i -lt $sizes.Count;$i++){ $w.Write([byte]($sizes[$i]%256));$w.Write([byte]($sizes[$i]%256));$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([uint32]$imgs[$i].Length);$w.Write([uint32]$off);$off+=$imgs[$i].Length }
$imgs | ForEach-Object { $w.Write([byte[]]$_) }
[IO.File]::WriteAllBytes("$dir\Dinamik.ico",$o.ToArray())
