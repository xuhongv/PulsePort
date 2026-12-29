Add-Type -AssemblyName System.Drawing
$ms=New-Object System.IO.MemoryStream
$w=New-Object System.IO.BinaryWriter($ms)
$w.Write([int16]0)
$w.Write([int16]1)
$w.Write([int16]1)
$w.Write([int]0)
$w.Write([int16]1)
$w.Write([int16]32)
$b=New-Object System.Drawing.Bitmap(256,256)
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode='AntiAlias'
$path=New-Object Drawing.Drawing2D.GraphicsPath
$path.AddArc(8,8,100,100,180,90)
$path.AddArc(148,8,100,100,270,90)
$path.AddArc(148,148,100,100,0,90)
$path.AddArc(8,148,100,100,90,90)
$path.CloseFigure()
$g.FillPath((New-Object Drawing.SolidBrush([Drawing.ColorTranslator]::FromHtml('#39DEBE'))),$path)
$p=New-Object Drawing.Pen([Drawing.ColorTranslator]::FromHtml('#0C1927'),19)
$p.LineJoin='Round'
$p.StartCap='Round'
$p.EndCap='Round'
$g.DrawLines($p,[Drawing.Point[]]@('40,132','79,132','105,59','146,195','171,124','216,124'))
$png=New-Object System.IO.MemoryStream
$b.Save($png,[Drawing.Imaging.ImageFormat]::Png)
$w.Write([int]$png.Length)
$w.Write([int]22)
$w.Write($png.ToArray())
[IO.File]::WriteAllBytes("$PSScriptRoot\..\src\PulsePort\PulsePort.ico",$ms.ToArray())
$g.Dispose()
$b.Dispose()
