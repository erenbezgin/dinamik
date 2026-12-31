[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$drive = New-Object IO.DriveInfo $env:SystemDrive
$free = [math]::Round($drive.AvailableFreeSpace / 1GB)
$total = [math]::Round($drive.TotalSize / 1GB)
$turkish = $env:DINAMIK_LANGUAGE -eq 'tr'
@{
    title    = "$($env:SystemDrive) $free GB $(if ($turkish) { 'bo' + [char]0x15F } else { 'free' })"
    text     = if ($turkish) { "Toplam $total GB" } else { "$total GB in total" }
    progress = 1 - $drive.AvailableFreeSpace / $drive.TotalSize
    notify   = if ($free -lt 10) { if ($turkish) { "Disk dolmak $([char]0xFC)zere" } else { 'The disk is almost full' } } else { $null }
} | ConvertTo-Json -Compress
