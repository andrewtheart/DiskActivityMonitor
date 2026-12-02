; Disk Activity Monitor setup - Portuguese (pt, Brazilian Portuguese) custom messages, translated from DiskActivityMonitor.en.isl.
;
; Every language listed in [Languages] of DiskActivityMonitor.iss has a copy of this file named
; DiskActivityMonitor.<code>.isl. To translate, replace the text after '=' and keep:
;   - every key name exactly as it is (no language prefix), one message per line;
;   - every %1, %2 ... placeholder, each exactly once; move them to where your grammar needs them.
;     The comment above each key says what they contain;
;   - %n (line break) and %n%n (blank line between paragraphs) in the same places;
;   - exactly one '&' in button captions that have one (it marks the keyboard accelerator);
;   - "Disk Activity Monitor" (the product name), PowerShell, Program Files, ProgramData,
;     services.msc, SSD/HDD and API untranslated;
;   - UTF-8 encoding WITH a byte order mark (BOM), or non-ASCII text will be garbled.
; Inno Setup's own wizard texts come from the language's wizard messages file, not from here.

[CustomMessages]

; [Tasks] checkbox on the "Select Additional Tasks" wizard page.
Task_AutoStart=Iniciar o ícone da bandeja automaticamente ao entrar (todos os usuários)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=Criar um atalho do painel na área de trabalho
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=Abrir pasta de dados
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Registrando o serviço do Windows...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=Iniciando o serviço...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=Coleta as tendências de leitura e gravação de SSD/HDD para proteger a durabilidade das unidades.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=Iniciar o %1 agora

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Preparando o Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=O instalador está protegendo as pastas e substituindo a instalação existente.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=Verificando o destino da instalação...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=Validando o destino da instalação...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=Verificando as pastas do aplicativo...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Validando o diretório Program Files...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=Protegendo o diretório do aplicativo...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=Protegendo o diretório do serviço...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=Protegendo o diretório da bandeja...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=Verificando o diretório de dados de monitoramento...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=Validando o diretório ProgramData...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=Protegendo o diretório de dados de monitoramento...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=Fechando o aplicativo da bandeja existente...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=Parando o serviço coletor...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=Aguardando o serviço coletor parar...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=Removendo o serviço coletor anterior...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=Aguardando a conclusão da remoção do serviço...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=Aplicando sua escolha para as configurações...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=Aplicando sua escolha para o banco de dados...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 bytes
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=Tamanho: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=Coletando desde: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=Última atualização: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=Foi encontrado um banco de dados de monitoramento de uma instalação anterior
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%nManter dados existentes continua adicionando a este histórico, então suas tendências, o histórico de durabilidade e o log de alertas são mantidos.%n%nExcluir dados existentes inicia um novo banco de dados vazio. O arquivo existente é renomeado com um carimbo de data/hora, na mesma pasta, para que você possa inspecioná-lo ou removê-lo; o instalador não apaga o seu histórico.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=Isso substitui o banco de dados de monitoramento ativo por um novo banco de dados vazio. Suas tendências, o histórico de durabilidade e o log de alertas não aparecerão mais no aplicativo. O banco de dados existente é renomeado com um carimbo de data/hora, ao lado do novo; o instalador não o apaga.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=Foram encontradas configurações de uma instalação anterior
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=Já existem configurações da máquina, preferências da conta atual ou credenciais de API.%n%nManter dados existentes reutiliza os valores salvos. As configurações adicionadas por esta versão usam os novos padrões.%n%nExcluir dados existentes começa com as configurações padrão e remove as credenciais de API salvas. Seu histórico de monitoramento não é afetado por essa escolha.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=Isso exclui as configurações da máquina, as preferências da conta atual e as credenciais de API salvas existentes. O histórico de monitoramento não é excluído.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&Excluir dados existentes
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=Manter dados existentes
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nTem certeza de que deseja continuar?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=Instalação do %1
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=O Disk Activity Monitor precisa ser fechado antes de a instalação continuar
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=O instalador detectou que o painel da bandeja ou o serviço coletor está em execução. Eles precisam ser parados antes que o instalador grave os novos arquivos do aplicativo.%n%nEscolha Fechar automaticamente para que o instalador os pare agora. Ou feche a bandeja e pare o serviço Disk Activity Monitor você mesmo e clique em Já fechei - continuar.
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=Fechar automaticamente
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=Já fechei - continuar
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=O Disk Activity Monitor ainda está em execução.%n%nFeche o painel da bandeja, pare o serviço Disk Activity Monitor e clique novamente em Já fechei - continuar.

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=O instalador se recusou a substituir um banco de dados acessado por meio de um ponto de nova análise:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=O instalador não conseguiu renomear o banco de dados existente:%n%1%n%nFeche tudo o que o estiver usando (incluindo o painel da bandeja) e execute o instalador novamente.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=O instalador se recusou a usar Program Files porque é um ponto de nova análise.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=Por segurança do serviço, o Disk Activity Monitor deve ser instalado exatamente em:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=O instalador se recusou a usar um diretório de aplicativo, serviço ou bandeja que é um ponto de nova análise.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=O instalador não conseguiu extrair o auxiliar de segurança de diretórios: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=O instalador não conseguiu validar ou proteger este diretório sem seguir pontos de nova análise:%n%1%nCódigo de saída do auxiliar de segurança: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=O instalador não conseguiu criar o diretório do aplicativo:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=O instalador se recusou a proteger um diretório de aplicativo que é um ponto de nova análise.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=O instalador se recusou a usar ProgramData porque é um ponto de nova análise.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=O instalador se recusou a usar o diretório de dados porque é um ponto de nova análise:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=O instalador não conseguiu criar o diretório de dados:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=O instalador se recusou a proteger o diretório de dados porque ele se tornou um ponto de nova análise:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=O instalador não pode usar o diretório de dados do Disk Activity Monitor porque ele é um ponto de nova análise.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=O instalador não conseguiu inspecionar ou parar com segurança o processo da bandeja instalado. Código de saída do PowerShell: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=O instalador não conseguiu inspecionar os processos instalados do Disk Activity Monitor.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=O instalador não conseguiu inspecionar os processos instalados do Disk Activity Monitor. Código de saída do PowerShell: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=A instalação foi cancelada antes que o aplicativo em execução fosse fechado.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=O instalador se recusou a excluir um arquivo de configurações que é um ponto de nova análise:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=O instalador não conseguiu remover o arquivo de configurações. Feche os programas que o estiverem usando:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=O instalador se recusou a excluir configurações por meio de um ponto de nova análise:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=O instalador não conseguiu cancelar o registro do serviço "%1" existente.%nA exclusão fica pendente enquanto algo ainda mantém o serviço aberto.%n%nFeche o console Serviços (services.msc) e o Gerenciador de Tarefas e execute o instalador novamente.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=O instalador terminou de copiar os arquivos, mas o serviço "%1" não está registrado.%n%nA coleta não será executada até que ele exista. Execute o instalador novamente ou registre-o manualmente com:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=Deseja manter as configurações do Disk Activity Monitor para uma futura reinstalação?%n%nEscolha Sim para mantê-las ou Não para excluir as configurações da máquina, as preferências e as credenciais de API salvas desta conta do Windows.%n%nSeu histórico de monitoramento permanecerá neste computador de qualquer forma.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nVocê pode remover os arquivos manualmente depois de verificar os caminhos deles.
