# User-only Gemini profile picker for the installed Hinata app. No secrets on the command line.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Security
$homeDir=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Hinata'
$vault=Join-Path $homeDir 'data\gemini-profiles'
$cli=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\Hinata\app\itachi-cli.exe'
[xml]$markup=@"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="Hinata | Gemini" Width="485" Height="450" WindowStartupLocation="CenterScreen" Background="#151725" Foreground="#F8F4FF" ResizeMode="NoResize">
<StackPanel Margin="28">
<TextBlock Text="Hinata  /  Gemini" FontSize="24" FontWeight="SemiBold"/>
<TextBlock Margin="0,12,0,12" TextWrapping="Wrap" Text="Enter one key at a time. Keys are encrypted for your Windows account. Choose which profile to use. The others stay offline."/>
<ComboBox Name="Profiles" Height="32" Margin="0,0,0,12"/>
<PasswordBox Name="Entry" Height="36" Padding="6" FontSize="16"/>
<Button Name="Add" Content="Save new encrypted profile" Height="34" Margin="0,10,0,12"/>
<TextBlock TextWrapping="Wrap" Text="Activating a profile replaces the current Gemini key. With Gemini active, Hinata sends requests and conversation audio to Google. Offline fallback stays available." Foreground="#DBD1F1"/>
<Button Name="Use" Content="Activate selected profile" Height="38" Background="#DCC7FF" Margin="0,14,0,8"/>
<TextBlock Name="Result" TextWrapping="Wrap" Foreground="#ACCFEF"/>
</StackPanel></Window>
"@
$win=[Windows.Markup.XamlReader]::Load([Xml.XmlNodeReader]::new($markup))
$list=$win.FindName('Profiles')
$entry=$win.FindName('Entry')
$note=$win.FindName('Result')
if(Test-Path $vault){foreach($f in Get-ChildItem $vault -Filter '*.bin' -File){if($f.BaseName -match '^Profile-[0-9]+$'){[void]$list.Items.Add($f.BaseName)}}}
$list.SelectedIndex=$list.Items.Count-1
$win.FindName('Add').Add_Click({
 try{
  if($entry.Password -notmatch '^(AQ[.][a-zA-Z0-9_-]{40,100}|AIza[a-zA-Z0-9_-]{35})$'){$note.Text='Enter one valid key without spaces.';return}
  $raw=[Text.Encoding]::UTF8.GetBytes($entry.Password)
  $sealed=[Security.Cryptography.ProtectedData]::Protect($raw,$null,'CurrentUser')
  [void][IO.Directory]::CreateDirectory($vault)
  $n=1
  do{$id="Profile-$n";$path=Join-Path $vault "$id.bin";$n++}while(Test-Path $path)
  [IO.File]::WriteAllBytes($path,$sealed)
  $list.SelectedIndex=$list.Items.Add($id)
  $note.Text="Saved $id. Activate it or add another key."
 }catch{$note.Text='Could not save the profile.'}
 finally{$entry.Clear();if($raw){[Array]::Clear($raw,0,$raw.Length)}}
})
$win.FindName('Use').Add_Click({
 if(!$list.SelectedItem){$note.Text='Save a profile first.';return}
 try{
  $data=[IO.File]::ReadAllBytes((Join-Path $vault ($list.SelectedItem+'.bin')))
  $raw=[Security.Cryptography.ProtectedData]::Unprotect($data,$null,'CurrentUser')
  $si=[Diagnostics.ProcessStartInfo]::new($cli,'key gemini')
  $si.UseShellExecute=$false;$si.CreateNoWindow=$true;$si.RedirectStandardInput=$true
  $si.RedirectStandardError=$true;$si.RedirectStandardOutput=$true
  $proc=[Diagnostics.Process]::Start($si)
  $proc.StandardInput.WriteLine([Text.Encoding]::UTF8.GetString($raw))
  $proc.StandardInput.Close()
  if(!$proc.WaitForExit(8000) -or $proc.ExitCode -ne 0){throw 'Connection failed'}
  foreach($kv in 'cloud.provider=gemini','mind.prefer=cloud','mind.cloud=true','voice.provider=gemini'){
    $pair=$kv.Split('=')
    & $cli settings.set "key=$($pair[0])" "value=$($pair[1])" | Out-Null
    if($LASTEXITCODE){throw 'Settings unavailable'}
  }
  $note.Text="Activated $($list.SelectedItem). Check the key in Settings > AI."
 }catch{$note.Text='Could not activate. Check Hinata is running.'}
 finally{if($raw){[Array]::Clear($raw,0,$raw.Length)};if($proc){$proc.Dispose()}}
})
[void]$win.ShowDialog()
