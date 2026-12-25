Add-Type -AssemblyName System.Drawing
$im=[Drawing.Bitmap]::new(256,256)
$g=[Drawing.Graphics]::FromImage($im)
$g.SmoothingMode='AntiAlias'
$p=[Drawing.Drawing2D.GraphicsPath]::new()
$p.AddArc(4,4,110,110,180,90)
$p.AddArc(142,4,110,110,270,90)
$p.AddArc(142,142,110,110,0,90)
$p.AddArc(4,142,110,110,90,90)
$p.CloseFigure()
$g.FillPath([Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(240,240),[Drawing.Color]::FromArgb(32,65,129),[Drawing.Color]::FromArgb(11,23,43)),$p)
$pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(95,237,193),22)
$pen.StartCap='Round'
$pen.EndCap='Round'
$g.DrawArc($pen,54,58,148,148,-52,284)
$pen.Color=[Drawing.Color]::White
$g.DrawLine($pen,128,46,128,126)
$stream=[IO.MemoryStream]::new()
$im.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
$f=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'PowerSwitch-v1.2.ico')))
$f.Write([byte[]](0,0,1,0,1,0,0,0,0,0,1,0,32,0))
$f.Write([int]$stream.Length)
$f.Write([int]22)
$f.Write($stream.ToArray())
$f.Dispose()
$g.Dispose()
$im.Dispose()

