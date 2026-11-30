# Deshace Mosaico: lo cierra, quita el arranque automático, vuelve a mostrar la barra de Windows
# y restaura fondo y tema desde respaldo.json.
# Uso:  powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Mosaico\restaurar.ps1"
$dest = Join-Path $env:LOCALAPPDATA 'Mosaico'
Add-Type @'
using System; using System.Runtime.InteropServices;
public class MosaicoUndo {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct ABD { public int cbSize; public IntPtr hWnd; public uint cb; public uint edge; public RECT rc; public IntPtr lParam; }
  [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint m, ref ABD d);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
  public static void ShowTaskbar() { var d = new ABD(); d.cbSize = Marshal.SizeOf(typeof(ABD)); d.hWnd = FindWindow("Shell_TrayWnd", null); d.lParam = (IntPtr)2; SHAppBarMessage(10, ref d); }
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  public static void DesktopIcons(bool show) {
    IntPtr view = FindWindowEx(FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
    IntPtr w = IntPtr.Zero;
    while (view == IntPtr.Zero && (w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero)
      view = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
    if (view == IntPtr.Zero) return;
    IntPtr list = FindWindowEx(view, IntPtr.Zero, "SysListView32", "FolderView");
    if (list != IntPtr.Zero && IsWindowVisible(list) != show) PostMessage(view, 0x111, (IntPtr)0x7402, IntPtr.Zero);
  }
}
'@

# 1. Cerrar Mosaico
$exe = Join-Path $dest 'Windarchy.exe'
if (-not (Test-Path $exe)) { $exe = Join-Path $dest 'Mosaico.exe' }   # versiones anteriores
if (Get-Process Windarchy, Mosaico -ErrorAction SilentlyContinue) {
    if (Test-Path $exe) { Start-Process $exe -ArgumentList '--salir' -Wait }
    for ($i = 0; $i -lt 10 -and (Get-Process Windarchy, Mosaico -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }
    Stop-Process -Name Windarchy, Mosaico -Force -ErrorAction SilentlyContinue
}

# 2. Quitar arranque automático y mostrar la barra de Windows
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Mosaico' -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName 'Mosaico' -Confirm:$false -ErrorAction SilentlyContinue
[MosaicoUndo]::ShowTaskbar()

# 3. Restaurar fondo y tema
$bk = Join-Path $dest 'respaldo.json'
if (Test-Path $bk) {
    $o = Get-Content $bk -Raw | ConvertFrom-Json
    $desk = 'HKCU:\Control Panel\Desktop'
    $pers = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
    if ($null -ne $o.WallpaperStyle) { Set-ItemProperty $desk -Name WallpaperStyle -Value $o.WallpaperStyle }
    if ($null -ne $o.TileWallpaper)  { Set-ItemProperty $desk -Name TileWallpaper  -Value $o.TileWallpaper }
    $wp = ''; if ($null -ne $o.WallPaper) { $wp = [string]$o.WallPaper }
    [MosaicoUndo]::SystemParametersInfo(0x14, 0, $wp, 3) | Out-Null
    foreach ($n in 'AppsUseLightTheme', 'SystemUsesLightTheme', 'EnableTransparency') {
        if ($null -ne $o.$n) { Set-ItemProperty $pers -Name $n -Value ([int]$o.$n) -Type DWord }
        else { Remove-ItemProperty $pers -Name $n -ErrorAction SilentlyContinue }
    }
    # Ajuste de ventanas e iconos del escritorio (un valor vacío en el respaldo = no existía: se borra y Windows usa el suyo)
    $adv = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
    $names = $o.PSObject.Properties.Name
    foreach ($n in 'EnableSnapAssistFlyout', 'EnableSnapBar', 'SnapAssist', 'HideIcons') {
        if ($names -notcontains $n) { continue }
        if ($null -ne $o.$n) { Set-ItemProperty $adv -Name $n -Value ([int]$o.$n) -Type DWord }
        else { Remove-ItemProperty $adv -Name $n -ErrorAction SilentlyContinue }
    }
    if ($names -contains 'WindowArrangementActive') {
        $wa = if ($null -ne $o.WindowArrangementActive) { [string]$o.WindowArrangementActive } else { '1' }
        Set-ItemProperty $desk -Name WindowArrangementActive -Value $wa
        [MosaicoUndo]::SystemParametersInfo(0x0083, [uint32]$wa, [IntPtr]::Zero, 3) | Out-Null
    }
    if ($names -contains 'HideIcons') { [MosaicoUndo]::DesktopIcons(-not ($o.HideIcons -eq 1)) }

    $r = [IntPtr]::Zero
    [MosaicoUndo]::SendMessageTimeout([IntPtr]0xffff, 0x1A, [IntPtr]::Zero, 'ImmersiveColorSet', 2, 3000, [ref]$r) | Out-Null
    "Fondo, tema, ajuste de ventanas e iconos del escritorio restaurados."
} else { "No hay respaldo.json: fondo y tema sin cambios." }
"Mosaico desactivado. Puedes borrar la carpeta $dest si ya no lo quieres."
