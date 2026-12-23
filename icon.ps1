using namespace System.Drawing
using namespace System.Drawing.Drawing2D
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$sizes=16,20,24,32,40,48,64,128,256
$frames=foreach($n in $sizes){
    $bmp=[Bitmap]::new($n,$n)
    $g=[Graphics]::FromImage($bmp)
    $g.SmoothingMode='AntiAlias'
    $g.PixelOffsetMode='HighQuality'
    $g.ScaleTransform($n/100,$n/100)
    $circle=[RectangleF]::new(6,6,88,88)
    $fill=[LinearGradientBrush]::new($circle,[Color]::FromArgb(41,59,94),[Color]::FromArgb(12,19,37),65)
    $g.FillEllipse($fill,$circle)
    $pen=[Pen]::new([Color]::FromArgb(126,182,255),$(if($n -le 24){10}else{7}))
    $pen.StartCap=$pen.EndCap='Round'
    $g.DrawArc($pen,14,14,72,72,132,276)
    $pen.Color=[Color]::FromArgb(115,246,200)
    $pen.LineJoin='Round'
    $g.DrawLines($pen,[PointF[]]@([PointF]::new(24,53),[PointF]::new(37,53),[PointF]::new(46,33),[PointF]::new(56,68),[PointF]::new(64,49),[PointF]::new(76,49)))
    $ms=[IO.MemoryStream]::new()
    $bmp.Save($ms,[Imaging.ImageFormat]::Png)
    if($n -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot/assets/monitor.png",$ms.ToArray())}
    ,$ms.ToArray()
    $ms.Dispose();$pen.Dispose();$fill.Dispose();$g.Dispose();$bmp.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot/assets/monitor.ico"))
try {
    $writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$sizes.Count)
    $offset=6+16*$sizes.Count
    for($i=0;$i -lt $sizes.Count;$i++){
        $side=[byte]($sizes[$i]%256)
        $writer.Write($side);$writer.Write($side);$writer.Write([int16]0)
        $writer.Write([int16]1);$writer.Write([int16]32)
        $writer.Write([int]$frames[$i].Length);$writer.Write([int]$offset)
        $offset+=$frames[$i].Length
    }
    foreach($frame in $frames){$writer.Write([byte[]]$frame)}
} finally {$writer.Dispose()}
