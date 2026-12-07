param([string]$Video, [int]$Step = 45)
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase
$outDir = Join-Path $PSScriptRoot '../reference'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$player = New-Object System.Windows.Media.MediaPlayer
$player.ScrubbingEnabled = $true
$player.Open([Uri]::new($Video))
function Pump([int]$ms) {
    $frame = New-Object System.Windows.Threading.DispatcherFrame
    $timer = New-Object System.Windows.Threading.DispatcherTimer
    $timer.Interval = [TimeSpan]::FromMilliseconds($ms)
    $timer.Add_Tick({ $timer.Stop(); $frame.Continue = $false }.GetNewClosure())
    $timer.Start()
    [System.Windows.Threading.Dispatcher]::PushFrame($frame)
}
Pump 2500
if (!$player.NaturalDuration.HasTimeSpan) { throw 'Cannot read video duration' }
$duration = $player.NaturalDuration.TimeSpan.TotalSeconds
Write-Output "Duration=$duration; Size=$($player.NaturalVideoWidth)x$($player.NaturalVideoHeight)"
$player.Play()
Pump 500
$player.Pause()
for ($sec = 0; $sec -lt $duration; $sec += $Step) {
    $player.Position = [TimeSpan]::FromSeconds($sec)
    Pump 500
    $drawing = New-Object System.Windows.Media.DrawingVisual
    $ctx = $drawing.RenderOpen()
    $ctx.DrawVideo($player, [System.Windows.Rect]::new(0,0,$player.NaturalVideoWidth,$player.NaturalVideoHeight))
    $ctx.Close()
    $bitmap = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($player.NaturalVideoWidth,$player.NaturalVideoHeight,96,96,[System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($drawing)
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $path = Join-Path $outDir ('frame-{0:D4}.png' -f $sec)
    $stream = [System.IO.File]::Create($path)
    $encoder.Save($stream)
    $stream.Dispose()
}
$player.Close()
