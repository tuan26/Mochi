# Mở ứng dụng thật, hỏi một câu có bài sẵn và chụp màn hình. Không cần Excel hay mạng.
param([string]$Exe, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
$A = [Windows.Automation.AutomationElement]
New-Item -ItemType Directory -Force $Out | Out-Null

function Wait-For([scriptblock]$Get, [string]$What) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  while ($sw.Elapsed.TotalSeconds -lt 20) {
    if ($p.HasExited) { throw "Kemigo exited with code $($p.ExitCode)" }
    $r = & $Get; if ($r) { return $r }
    Start-Sleep -Milliseconds 100
  }
  Shot 'failure'; throw "Not found: $What"
}
function By($prop, $value) { [Windows.Automation.PropertyCondition]::new($prop, $value) }
function Shot($name) {
  $b = [Windows.Forms.SystemInformation]::VirtualScreen
  $bmp = [Drawing.Bitmap]::new($b.Width, $b.Height)
  [Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size)
  $bmp.Save((Join-Path (Resolve-Path $Out) "$name.png"))
}

$start = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process $Exe -PassThru
try {
  $box = Wait-For { $A::RootElement.FindFirst('Descendants', [Windows.Automation.AndCondition]::new((By $A::ProcessIdProperty $p.Id), (By $A::AutomationIdProperty 'Question'))) } 'question box'
  "Chat ready after $($start.ElapsedMilliseconds) ms"
  $windows = $A::RootElement.FindAll('Children', (By $A::ProcessIdProperty $p.Id))
  if ($windows.Count -lt 2) { throw "Expected character and chat windows, got $($windows.Count)" }
  if (-not ($windows | Where-Object { $_.Current.Name -eq 'Mướp' })) { throw "Expected the cat to be named Mướp, got: $($windows.Current.Name -join ', ')" }
  Start-Sleep 1; Shot '1-start'

  $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('lam sao tinh tong')
  $chat = $windows | Where-Object { $_.FindFirst('Descendants', (By $A::AutomationIdProperty 'Question')) } | Select-Object -First 1
  $chat.FindFirst('Descendants', (By $A::AutomationIdProperty 'SendButton')).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
  $null = Wait-For { $chat.FindFirst('Descendants', (By $A::AutomationIdProperty 'Instruction')) } 'lesson card'
  Start-Sleep 2; Shot '2-lesson'
  $p.Refresh()
  if ($p.HasExited) { throw 'Kemigo crashed during the lesson' }

  # Làm giúp tôi khi chưa mở Excel: phải giải thích, không được treo hay thoát.
  $chat.FindFirst('Descendants', (By $A::AutomationIdProperty 'HelpMode')).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
  $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('tính tổng cột Tiền')
  $chat.FindFirst('Descendants', (By $A::AutomationIdProperty 'SendButton')).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
  $null = Wait-For {
    $chat.FindAll('Descendants', (By $A::ControlTypeProperty ([Windows.Automation.ControlType]::Edit))) |
      Where-Object { $_.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -like '*mở file Excel*' }
  } 'open-Excel message'
  Start-Sleep 1; Shot '3-help'

  # Phím tắt: đang mở thì ẩn khung chat, bấm lần nữa thì hiện lại.
  [Windows.Forms.SendKeys]::SendWait('^%m')
  $null = Wait-For { $A::RootElement.FindAll('Children', (By $A::ProcessIdProperty $p.Id)).Count -eq 1 } 'chat hidden by hotkey'
  [Windows.Forms.SendKeys]::SendWait('^%m')
  $null = Wait-For { $A::RootElement.FindAll('Children', (By $A::ProcessIdProperty $p.Id)).Count -ge 2 } 'chat shown by hotkey'
  "Hotkey works"
  $p.Refresh()
  "Working set: $([int]($p.WorkingSet64/1MB)) MB; private: $([int]($p.PrivateMemorySize64/1MB)) MB"
} finally { if (-not $p.HasExited) { Stop-Process -Id $p.Id } }
