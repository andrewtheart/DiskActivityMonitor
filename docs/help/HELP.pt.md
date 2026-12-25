---
lang: pt
pagetitle: Ajuda do Disk Activity Monitor
---

# Guia de ajuda do Disk Activity Monitor {#disk-activity-monitor-help-guide}

Este guia aborda instalação, uso diário, alertas, diagnóstico de integridade das unidades, pesquisa do TBW nominal, a interface de linha de comando, manutenção, solução de problemas e builds de versão.

No painel da bandeja, selecione o botão **?** na parte superior para abrir este guia em uma janela modal. O build converte esta fonte Markdown em um `HELP.html` formatado e navegável; os links externos abrem no navegador padrão, e `Esc` fecha a janela modal.

Para detalhes de arquitetura e voltados a colaboradores, consulte [README.md](README.md). Para observações específicas do instalador, consulte [installer/README.md](installer/README.md).

## Conteúdo {#contents}

- [O que o Disk Activity Monitor mede](#what-disk-activity-monitor-measures)
- [Instalar e iniciar](#install-and-start)
- [Tour pelo painel](#dashboard-tour)
- [Durabilidade do SSD e Vida útil usada](#ssd-endurance-and-drive-life-used)
- [Pesquisa do TBW nominal](#rated-tbw-lookup)
- [Alertas, descarte e adiamento](#alerts-dismissal-and-snoozing)
- [Verificação SMART ao vivo](#live-smart-scan)
- [Principais solicitações de gravação de aplicativos](#top-application-write-requests)
- [Regras de suspensão automática](#auto-suspend-rules)
- [Idioma](#language)
- [Referência de configurações](#settings-reference)
- [Guia da linha de comando](#command-line-guide)
- [Arquivos, privacidade e backup](#files-privacy-and-backup)
- [Solução de problemas](#troubleshooting)
- [Desinstalar e redefinir](#uninstall-and-reset)
- [Fluxos de trabalho de desenvolvimento e versão](#developer-and-release-workflows)

---

## O que o Disk Activity Monitor mede {#what-disk-activity-monitor-measures}

O Disk Activity Monitor combina várias fontes de dados do Windows:

- **Contadores de desempenho do disco físico** fornecem o tráfego real de leitura/gravação que chega a cada disco.
- **Eventos FileIO do ETW do kernel** atribuem as solicitações lógicas de E/S de arquivos aos processos.
- **Dados de armazenamento/WMI do Windows** identificam discos, tipo de mídia, mapeamentos de volume, integridade e informações de confiabilidade.
- **Telemetria SMART/NVMe** fornece gravações totais, desgaste, temperatura, capacidade de reserva, erros de mídia, desligamentos inseguros e campos relacionados, quando há suporte.
- **Evento 11 de Disk no log do Sistema do Windows** revela erros recorrentes no caminho da controladora que podem indicar instabilidade no cabo, na porta, na alimentação, no gabinete ou na controladora.

Dois números parecidos têm significados diferentes:

1. **Gravações por disco** são o tráfego do dispositivo físico e são a entrada oficial para o acompanhamento da durabilidade do SSD.
2. **Gravações por processo** são solicitações lógicas de gravação em arquivos feitas pelo software. Cache, agrupamento, dados sobrescritos e atividade em vários discos podem fazer esses totais diferirem das gravações físicas no disco.

O coletor agrega as amostras em intervalos SQLite de um minuto. O painel então consolida esses intervalos em exibições por hora, por dia e por semana.

### Unidades de medida {#units}

Todos os tamanhos de dados e taxas de transferência usam unidades decimais do SI, a mesma convenção das capacidades das unidades
e dos TBW nominais dos fabricantes: 1 KB = 1.000 bytes, 1 MB = 1.000.000 bytes, 1 GB = 10^9 bytes e
1 TB = 10^12 bytes. Por isso, as gravações totais podem ser comparadas diretamente com um TBW nominal. Configurações de
tamanho, como os limites dos alertas de gravação, o piso de ruído dos processos, o piso por arquivo, o
aviso de tamanho do banco de dados e o tamanho máximo do instalador, usam as mesmas unidades. As únicas exceções
são os dois limites de memória do acompanhamento ao vivo, que são indicados em KiB (1 KiB = 1.024 bytes).

As versões anteriores à 1.4.18 exibiam quantidades binárias com rótulos decimais, então as mesmas gravações totais
pareciam cerca de 9% menores em TB, e um limite de `10` GB na verdade significava 10,74 GB decimais.
Os valores de limite nas configurações existentes são mantidos como foram inseridos e agora significam a quantidade decimal mostrada.

---

## Instalar e iniciar {#install-and-start}

### Recomendado: instalador autocontido {#recommended-self-contained-installer}

Baixe o instalador adequado na [versão mais recente no GitHub](https://github.com/andrewtheart/DiskActivityMonitor/releases/latest):

- `DiskActivityMonitor-Setup-<version>-x64.exe` para PCs comuns com Windows de 64 bits.
- `DiskActivityMonitor-Setup-<version>-x86.exe` para Windows de 32 bits.

O instalador é autocontido; o computador de destino não precisa de um runtime do .NET instalado separadamente. Ele instala:

- O serviço do Windows `DiskActivityMonitor`, executado como LocalSystem e iniciado automaticamente.
- O painel da bandeja.
- Integração com o menu Iniciar e, opcionalmente, inicialização ao entrar.

### Reinstalar ou atualizar {#reinstalling-or-upgrading}

O instalador fecha a bandeja em execução, para e cancela o registro do serviço existente, aguarda até que o Windows
tenha realmente removido o registro, substitui os arquivos e registra o serviço novamente. Se a
instalação for anulada depois que o registro do serviço foi cancelado, o instalador restaura o registro a partir
do binário do serviço que ainda estiver no disco.

Quando há dados anteriores, você responde a duas perguntas. Ambas oferecem os mesmos dois botões:
**Excluir dados existentes** à esquerda e **Manter dados existentes** à direita, com a opção de manter
selecionada como padrão.

1. **Configurações** - mantenha os limites, as preferências e as credenciais de API existentes ou comece com os
   padrões.
2. **Banco de dados** - mantenha seu histórico de monitoramento ou comece um novo banco de dados vazio. A pergunta mostra o
   caminho do banco de dados, o tamanho, quando a coleta começou e quando ele foi atualizado pela última vez. Se você optar por
   excluir, o `diskactivity.db` existente e seus arquivos de diário `-wal`/`-shm` são renomeados para
   `diskactivity-replaced-<timestamp>.db` na mesma pasta, então nada é realmente apagado e você
   pode remover ou inspecionar o arquivo morto você mesmo.

As duas perguntas são ignoradas quando o instalador é executado com `/SUPPRESSMSGBOXES`; nesse caso, os padrões
(manter configurações, manter banco de dados) se aplicam.

### Execução para desenvolvimento {#development-launch}

Na raiz do repositório:

```powershell
.\run.ps1
```

Para forçar um build primeiro:

```powershell
.\run.ps1 -Build
```

Ou inicie os processos de desenvolvimento do serviço e da bandeja separadamente:

```powershell
.\scripts\run-dev.ps1
```

Executar o coletor sem elevação é suportado para desenvolvimento, mas a atribuição de processos via ETW e alguns dados SMART/de confiabilidade podem não estar disponíveis. Nesse caso, o coletor recorre aos contadores de E/S de processos do Win32, mais abrangentes.

### Instalação do serviço por script {#scripted-service-installation}

Em um prompt do PowerShell com privilégios elevados, na raiz do repositório:

```powershell
.\scripts\install.ps1
```

Isso publica arquivos de preparação no diretório `publish` do repositório, copia os arquivos executáveis para o diretório `%ProgramFiles%\Disk Activity Monitor Dev` protegido por ACL, recria o serviço a partir desse caminho protegido, inicia-o, adiciona um atalho de Inicialização e abre o painel.

---

## Tour pelo painel {#dashboard-tour}

### Cabeçalho {#header}

- **Seletor de disco:** escolhe um disco físico ou **Todos os discos**. As unidades que o coletor
  vê no momento são listadas primeiro e, entre elas, os SSDs primeiro. Na primeira abertura, o painel seleciona o SSD que
  contém o Windows, quando houver um. O modo de todos os discos soma os valores de resumo, de tendência e de taxa de
  transferência; o gráfico ao vivo mantém séries separadas de leitura/gravação para cada disco. O desgaste SMART, a porcentagem
  do TBW e o tempo até o TBW permanecem por unidade, porque esses valores de integridade não podem ser combinados com segurança.
- **Unidades substituídas ou desconectadas:** o histórico, os totais de vida útil e as configurações de TBW e de alertas
  por unidade pertencem à unidade física, reconhecida pelo identificador que o Windows informa para ela, e não
  ao número de disco do Windows, que pode mudar depois de uma reconexão ou reinicialização. Uma unidade que não está mais
  conectada mantém seu histórico e é listada como **não conectado**; uma unidade diferente que
  recebe o antigo número de disco começa com o próprio histórico e as próprias configurações.
- **Atualizar:** lê novamente os dados atuais imediatamente.
- **Configurações:** alterna entre o painel e a configuração editável.

### Cartões de resumo {#summary-cards}

Os cartões mostram:

- Gravações de hoje.
- Gravações nas últimas 24 horas.
- Gravações nos últimos sete dias.
- Tempo projetado até o TBW nominal configurado, na taxa de gravação recente.

### Painel de durabilidade do SSD {#ssd-endurance-panel}

Este painel exibe:

- O TBW nominal ou o intervalo de valores configurado.
- A Vida útil usada.
- Os bytes totais gravados/lidos, quando a unidade os expõe.
- O tempo até o TBW nominal.
- A média recente de gravações por hora, dia e semana.

### Gráfico de tendência {#trend-chart}

A linha **Total gravado ao longo do tempo** pode mostrar:

- **1h:** a última hora.
- **24h:** o último dia.
- **7d:** a última semana.
- **30d:** o último mês.
- **Personalizado:** datas de início e de fim (**De** e **Até**) escolhidas por você. A data final é inclusiva; escolher hoje
  termina no horário atual.

O cartão informa o aumento absoluto no intervalo e uma taxa média por hora, dia ou semana.
O gráfico escolhe automaticamente pontos na escala de minutos, horas ou dias para que intervalos longos continuem legíveis.
Aponte para o gráfico e use a roda do mouse ou um gesto de rolagem no touchpad para passar por janelas de tempo mais curtas ou
mais longas. O gráfico de atividade ao vivo aceita o mesmo gesto dentro da janela de retenção configurada.
Passe o mouse sobre um vértice da linha para ver o carimbo de data/hora local exato e o valor numérico. As barras e
os segmentos de rosca oferecem a mesma dica de ferramenta com o valor exato.

Quando o disco informa os bytes totais gravados via SMART/NVMe, a extremidade atual da linha é
ancorada nesse valor da unidade. Os valores anteriores são reconstruídos subtraindo as gravações físicas que
o coletor registrou. Se as gravações totais não estiverem disponíveis, a linha é o total acumulado de gravações
físicas registrado desde o início do monitoramento. Um período em que o serviço ou o computador estava parado é
desconhecido; o gráfico não inventa gravações nem as distribui por esse intervalo.

### Taxa de transferência {#throughput}

O cartão de taxa de transferência mostra a média, a mediana e o minuto mais intenso em MB/s para 1 hora, 24 horas, 7 dias ou 30 dias.

A média e a mediana usam apenas os minutos em que o coletor estava de fato monitorando e leu os contadores de todos os
discos selecionados. Um minuto monitorado sem atividade de disco conta como zero; um minuto perdido
porque o serviço ou o computador estava parado, ou porque os contadores de um disco selecionado não puderam ser
lidos, não conta. O cartão mostra a cobertura do monitoramento no período selecionado. Quando a cobertura atinge o
limite de alta cobertura configurado, ele também mostra uma média por calendário. Abaixo desse limite,
a média por calendário é omitida, em vez de tratar o tempo ausente como ocioso.

### Aparência dos gráficos e painéis recolhíveis {#chart-appearance-and-collapsible-panels}

Clique com o botão direito em um gráfico do painel e escolha **Configurar gráfico** para editar as cores das séries visíveis.
O gráfico ao vivo expõe uma cor de leitura e uma de gravação para cada disco selecionado; as métricas agregadas expõem
a própria cor. Insira uma cor hexadecimal de seis dígitos ou use o seletor de cores do Windows. Essas substituições são
armazenadas para o usuário atual do Windows.

Cada cartão de nível superior do painel e das configurações tem uma pequena divisa no canto superior direito. Recolher um cartão
mantém o título visível e lembra o estado para o usuário atual do Windows.

### Processos e Central de alertas {#processes-and-alert-center}

- **Principais solicitações de gravação de aplicativos** classifica as gravações lógicas por processo no intervalo de tempo selecionado.
- **Central de alertas** mostra os alertas não descartados da última hora.
- **Pesquisa de alertas** filtra as linhas visíveis da Central de alertas por título ou mensagem; a correspondência não diferencia maiúsculas de minúsculas.
- **Todos os alertas** abre o histórico completo de alertas retido, incluindo os registros descartados.

### Comportamento da bandeja {#tray-behavior}

Fechar o painel o oculta; a coleta continua. Use o ícone da bandeja para reabri-lo. O menu da bandeja inclui:

- Abrir painel.
- Abrir pasta de dados.
- Sair.

Sair da bandeja não para o serviço do Windows.

### Unidades monitoradas {#monitored-drives}

**Configurações -> Unidades monitoradas** lista todas as unidades registradas. Somente as marcadas são
monitoradas. Enquanto você não escolher, o tipo da unidade decide:

- SSDs, incluindo unidades Optane, são monitorados.
- Discos rígidos, discos virtuais e unidades de mídia desconhecida não são monitorados. Um disco virtual é
  fornecido por software: um disco RAM ou um VHD montado. Muitas unidades USB são de mídia desconhecida;
  se uma delas for um SSD, marque-a você mesmo.
- A unidade de onde o Windows é executado é monitorada, seja qual for o tipo dela.

Descobrir o tipo não lê nem grava dados na unidade. Unidades de disquete e unidades ópticas não são listadas,
porque o Windows não mantém contadores de disco físico para elas.

Salve para aplicar uma alteração. Enquanto uma unidade não é monitorada:

- O coletor não registra as leituras nem as gravações dela e não lê os dados SMART dela, e não são gerados
  alertas da unidade nem de erro de controladora. Para os dados SMART, a alteração passa a valer na próxima
  varredura de unidades, em até cinco minutos.
- Os arquivos nas letras de unidade dela não contam nos totais por processo nem no histórico por arquivo.
  Isso requer ETW: os contadores Win32 alternativos não sabem em qual unidade um processo grava.
- **Todos os discos** e a dica de ferramenta da bandeja abrangem apenas as unidades monitoradas. Selecione a
  própria unidade para ver o histórico já registrado; nada é excluído.
- O tempo fora do monitoramento conta como não monitorado, e não como ocioso, então a taxa de gravação dela
  continua correta quando você volta a monitorá-la.

O Windows ainda é consultado sobre quais unidades estão presentes, então a unidade permanece nas listas.
**Executar verificação SMART ao vivo** a partir de um dos alertas anteriores dela ainda a lê.

---

## Durabilidade do SSD e Vida útil usada {#ssd-endurance-and-drive-life-used}

### TBW nominal {#rated-tbw}

TBW significa **terabytes gravados** (terabytes written), o valor nominal de durabilidade de gravação informado pelo fabricante. Configure um valor para cada SSD sempre que possível. Quando o valor é desconhecido, o painel usa e indica uma **estimativa conservadora de 150 a 600 TBW**.

Um valor nominal pode ser:

- Um valor único, como `600 TBW`.
- Um intervalo inferior/superior, quando o modelo ou a capacidade exata são incertos.

As configurações oferecem uma escolha explícita entre **Valor único** e **Intervalo de valores**. O modo de intervalo exige um máximo maior que o mínimo. Os intervalos do painel são sempre mostrados do menor para o maior, por exemplo `Drive Life Used: 3% to 10%`.

### Precisão da Vida útil usada {#drive-life-used-precision}

Quando a telemetria de gravações totais e um TBW nominal estão disponíveis, a Vida útil usada é calculada como:

$$
\text{Vida útil usada} = \frac{\text{Bytes totais gravados}}{\text{TBW nominal em bytes}} \times 100
$$

O painel mostra até duas casas decimais. Por exemplo, ele pode mostrar `~10.38%`.

Muitas unidades expõem o campo nativo de desgaste SMART apenas como um número inteiro. Quando o TBW nominal desta
unidade está configurado, o cálculo preciso de gravações totais/TBW é o valor principal e o
valor SMART em porcentagem inteira é mostrado como contexto. Quando o valor nominal é apenas o intervalo
padrão presumido, o próprio desgaste SMART da unidade passa a ser o valor principal, e a participação no intervalo
presumido é mostrada como contexto, porque um valor nominal genérico não é evidência sobre esta unidade. Se as
gravações totais não estiverem disponíveis, o painel usa o valor de desgaste SMART em porcentagem inteira da unidade; se o desgaste SMART
não estiver disponível, ele usa as gravações totais em relação ao valor nominal em vigor.

### Ressalvas das projeções {#projection-caveats}

O valor projetado de anos até o TBW usa a média recente por tempo monitorado e só é mostrado quando
a cobertura recente do monitoramento atinge o limite de alta cobertura configurado. Isso evita que um longo
desligamento do serviço faça a vida útil da unidade parecer artificialmente longa. Não é uma previsão de falha nem um
cálculo de garantia. Mudanças na carga de trabalho podem alterar a projeção de forma significativa.

A cobertura de uma unidade conta apenas os minutos em que os contadores de desempenho da própria unidade foram lidos.
Se o Windows parar de retornar leituras de uma unidade enquanto o coletor continua em execução, esses minutos
ficam ausentes para essa unidade, e não ociosos: eles reduzem a cobertura dela, e a taxa de gravação é
calculada a partir dos minutos em que ela foi medida. Uma unidade conectada, mas ociosa, ainda tem cobertura
total, porque os contadores retornam leituras zero válidas. Uma unidade desconectada não
deve ser lida, então a ausência dela não reduz a cobertura. Quando uma unidade fica sem medição por dois
minutos seguidos, o serviço registra um aviso com o nome da unidade e o erro do contador, e outro
aviso quando as leituras voltam.

Quando existe histórico suficiente para a **Janela de cobertura de durabilidade** configurada, a cobertura recente é um
valor móvel ao longo desse número de dias (7 por padrão, configurável de 1 a 365). Cada novo minuto
monitorado também remove o minuto de exatamente uma janela de cobertura antes. Por isso, a cobertura pode
permanecer inalterada com o monitoramento ativo quando um minuto monitorado substitui outro minuto
monitorado; ela aumenta quando um minuto ausente antigo sai da janela. O painel mostra tanto a
porcentagem quanto as contagens de minutos monitorados/solicitados para que esse comportamento fique visível.

### Alertas de durabilidade {#endurance-alerts}

O perfil padrão se aplica a todos os SSDs e tem três condições habilitadas de forma independente:

- O **tempo projetado até o limite de durabilidade** fica abaixo de **1 ano**.
- A **durabilidade restante informada pelo SMART** cai para **20% ou menos**. Isso usa apenas o valor de desgaste
  SMART/NVMe da própria unidade.
- As **gravações totais atingem 80% do TBW nominal** (intervalo aceito: 1-1000%). Com um intervalo de valores
  configurado, a porcentagem é medida em relação ao limite inferior. Configurações salvas por uma versão
  anterior à 1.4.18, quando a condição de porcentagem restante também cobria o consumo de TBW, herdam essa
  escolha: a condição só é habilitada se a condição de porcentagem restante estava habilitada, em
  `100 - remaining%` (por exemplo, 5% restante vira 95% do TBW).

Cada condição usa a evidência mais específica disponível:

| Condição | Fonte, em ordem de preferência |
|---|---|
| Durabilidade restante informada pelo SMART | Somente o desgaste SMART da unidade. Unidades que não informam desgaste nunca a disparam. |
| Gravações totais vs. TBW | O valor nominal configurado desta unidade. O intervalo padrão presumido só é usado quando a unidade não informa desgaste SMART. |
| Tempo projetado até o limite de durabilidade | O valor nominal configurado desta unidade; caso contrário, 100% de desgaste SMART, extrapolado da taxa de desgaste da unidade; caso contrário, o intervalo padrão presumido. |

As unidades NVMe continuam contando o desgaste além de 100% quando a durabilidade nominal é excedida (até 255%), e
esses valores são mantidos: uma unidade que informa 115% usado tem 0% restante.

A extrapolação SMART divide as gravações totais pelo desgaste informado. Como as unidades informam porcentagens
inteiras, a projeção é mostrada como um intervalo entre `w%` e `w+1%` usado, e a extremidade mais curta é
comparada com o limite.

Cada notificação indica a medição que a disparou, diz se o TBW nominal está
configurado ou presumido e inclui o desgaste SMART da unidade quando ele é informado, logo após
o primeiro motivo, para que ele continue visível quando o Windows encurta uma notificação longa. Somente o desgaste SMART,
a medição que a própria unidade faz do seu desgaste, leva ao conselho de planejar uma substituição. Um TBW
nominal configurado é um orçamento de gravação, e não um ponto de fim de vida útil, então as notificações baseadas em TBW aconselham
fazer backup e acompanhar a integridade SMART. Quando a única evidência é um TBW nominal presumido, a
notificação sugere definir o TBW nominal da unidade (ou usar **Pesquisar TBW nominal**).

Quando as gravações totais já ultrapassaram um TBW alvo, a notificação e o painel informam isso
("Atingido" ou, para um intervalo, "Limite inferior atingido") em vez de prever um tempo restante. Uma
ultrapassagem é um fato conhecido, então ela é informada mesmo antes de haver cobertura de monitoramento suficiente para uma
projeção da taxa de gravação; da mesma forma, quando nenhum TBW nominal por unidade está configurado, uma unidade cujo desgaste SMART
já está em 100% ou mais dispara a condição de tempo projetado sem precisar de um
contador de gravações totais. Atingir um TBW nominal não é o
fim da vida útil; verifique o desgaste SMART para ver a medição da própria unidade. Uma unidade totalmente monitorada que não gravou
nada recentemente não tem taxa de gravação para projetar, e o painel, a CLI e as notificações informam isso
em vez de pedir mais cobertura de monitoramento. Se o TBW nominal efetivo for 0 (por exemplo,
`defaultSsdTbw` definido como 0 sem valor nominal por unidade), as porcentagens de TBW e o tempo até o TBW não são mostrados
e somente as condições baseadas em SMART podem disparar.

O valor de tempo aceita **dias**, **meses** ou **anos**. Selecione **Todos os discos** antes de
abrir as Configurações para editar o perfil padrão. Selecione um disco e habilite **Substituir os padrões para este
disco** para definir condições diferentes apenas para essa unidade. Remover a substituição faz a unidade
voltar imediatamente ao perfil global.

As projeções baseadas em TBW subtraem as gravações totais quando a unidade as expõe; caso contrário, as gravações observadas
desde o início do monitoramento. As gravações feitas antes do início do monitoramento ficam então desconhecidas, então o painel, o
comando `dam endurance` e a notificação dizem que a projeção pode ser otimista.
As projeções só são avaliadas com cobertura de monitoramento suficiente. Uma condição
ultrapassada cria uma linha na Central de alertas e uma notificação nativa do Windows. Ambas oferecem as
mesmas opções de adiamento: 5 minutos, 30 minutos, 1 hora, 1 dia e 1 semana. Esse adiamento se limita à regra
de durabilidade daquele disco; outros discos e famílias de alertas continuam normalmente.

---

## Pesquisa do TBW nominal {#rated-tbw-lookup}

### Configuração guiada {#guided-setup}

Se nenhuma chave do Serper estiver configurada, a inicialização normal da bandeja oferece a configuração opcional da pesquisa online:

- **Configurar:** abre a etapa de configuração do Serper.
- **Agora não:** fecha o aviso; ele volta na próxima inicialização.
- **Não mostrar novamente:** suprime o aviso na inicialização.

Você pode reabrir a configuração guiada nas Configurações a qualquer momento.

### Escolher um método de análise {#choose-an-analysis-method}

As configurações oferecem duas opções distintas:

- **Verificação com Foundry Local:** usa um modelo no dispositivo para extrair afirmações e depois valida cada afirmação em relação às evidências da fonte.
- **Análise de evidências somente com Serper:** modo degradado que nunca instala nem inicia o Foundry. Ele aceita de forma determinística apenas valores de TBW vinculados explicitamente à capacidade do modelo solicitado nos títulos/trechos do Serper.

Os dois modos exigem uma ação explícita de **Aplicar valor único** ou **Aplicar intervalo** antes de alterar o valor nominal da unidade. Quando vários valores respaldados por fontes discordam, aplicar o intervalo completo preserva essa incerteza.

### Instalar o Foundry Local pelo app {#install-foundry-local-in-app}

Quando a janela da pesquisa informar que o Foundry Local está ausente, selecione **Instalar o Foundry Local**.
O app então:

1. Usa o Gerenciador de Pacotes do Windows para instalar exatamente o pacote oficial `Microsoft.FoundryLocal`
  da fonte `winget`.
2. Verifica a instalação com `foundry --version`.
3. Procura um modelo compatível no dispositivo.
4. Oferece o download separado do modelo quando ainda for necessário e depois retoma a pesquisa.

A instalação só começa depois que você seleciona o botão. Os contratos do pacote e da fonte são aceitos
para essa instalação solicitada, e o Windows pode solicitar aprovação. Se o `winget` não estiver disponível,
instale ou atualize o **Instalador de Aplicativo** pela Microsoft Store e tente novamente. Os pré-requisitos atuais
da Microsoft para o Foundry Local incluem o Windows 11 versão 24H2 ou posterior e hardware de GPU compatível com
DirectX 12; sistemas sem suporte recebem o erro do gerenciador de pacotes na janela.

### Privacidade e fluxo de dados {#privacy-and-data-flow}

Uma pesquisa com Foundry usa duas etapas:

1. **Pesquisa na Web com o Serper:** envia o modelo da unidade e os termos de pesquisa ao Serper.
2. **Verificação com Foundry Local:** analisa as evidências retornadas localmente no computador.

O app rejeita valores candidatos que não sejam respaldados explicitamente pelo texto da fonte ou que não correspondam à capacidade da unidade solicitada.

O modo somente Serper faz a mesma pesquisa na Web, mas substitui a etapa 2 por uma análise determinística. Ele é claramente identificado como degradado e não alega verificação por IA local.

### Armazenamento das chaves de API {#api-key-storage}

As chaves de API do Google e do Serper são armazenadas por usuário do Windows em:

`%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json`

As chaves são criptografadas com a DPAPI do Windows no escopo `CurrentUser`. Uma chave criptografada para uma conta do Windows não pode ser descriptografada por outra conta. Campos de chave legados em texto simples são migrados para campos protegidos quando carregados.

Alternativas por variáveis de ambiente também são suportadas:

- `SERPER_API_KEY`
- `GOOGLE_API_KEY`
- `GOOGLE_CSE_ID`

O Serper é o provedor padrão e recomendado para novos usuários. O Google Custom Search continua disponível apenas para clientes existentes/antigos.

### Executar uma pesquisa {#run-a-lookup}

1. Selecione o SSD.
2. Clique com o botão direito no indicador **TBW nominal/estimado**.
3. Escolha **Pesquisar TBW nominal**.
4. Revise as fontes, a concordância entre fontes e os valores candidatos.
5. Selecione **Aplicar valor único** para um valor ou **Aplicar intervalo** para manter valores conflitantes com respaldo.

Nada muda até que um candidato seja aplicado explicitamente.

---

## Alertas, descarte e adiamento {#alerts-dismissal-and-snoozing}

### Tipos de alerta {#alert-types}

O coletor pode gerar alertas para:

- Gravações altas no SSD em uma hora.
- Gravações altas ou críticas no SSD em 24 horas.
- Gravações altas por processo em uma hora.
- Gravações combinadas altas dos processos.
- Durabilidade restante informada pelo SMART, gravações totais que atingem uma parte do TBW nominal ou
  tempo projetado até o limite de durabilidade abaixo dos limites configurados.
- Erros repetidos de controladora do evento 11 de Disk do Windows.

O tempo de espera impede que a mesma regra e o mesmo escopo criem alertas continuamente.

### Central de alertas {#alert-center}

A Central de alertas principal mostra uma linha agrupada por regra para as ocorrências não descartadas da última hora. As repetições são resumidas com uma contagem.

### Descartar um alerta {#dismiss-an-alert}

Use uma das opções:

- O botão **x** em uma linha.
- Clique com o botão direito e escolha **Descartar da Central de alertas**.

Como uma linha pode representar várias ocorrências repetidas, descartar a linha descarta todas as ocorrências representadas por ela. O descarte persiste entre reinicializações.

O descarte **não** desabilita a regra de alerta. Uma ocorrência futura pode aparecer novamente.

### Ver ou restaurar alertas descartados {#view-or-restore-dismissed-alerts}

1. Selecione **Todos os alertas** no canto superior direito da Central de alertas.
2. Encontre um registro marcado como **Descartado**.
3. Selecione **Restaurar** para que essa ocorrência volte a poder aparecer na Central de alertas principal (se ainda estiver dentro da janela de uma hora).

Os registros descartados permanecem armazenados até que a limpeza normal de retenção os remova.

### Adiar versus descartar {#snooze-versus-dismiss}

- **Descartar** oculta as ocorrências de alertas registradas.
- **Adiar processo** suprime novos alertas de um processo até o momento escolhido. Os alertas por processo
  verificam os três processos que mais gravaram na última hora e que não estão adiados, então um processo adiado nunca
  oculta outro processo que esteja acima do limite.
- **Adiar aviso de durabilidade** suprime apenas a regra de durabilidade daquele disco até o momento escolhido.
- **Adiar todos os alertas** suprime toda nova avaliação de alertas até o momento escolhido.

Use o descarte depois de revisar uma notificação. Use o adiamento quando você espera uma carga de trabalho conhecida e temporariamente não quer novos alertas.

### Ícone da bandeja {#tray-icon}

O ícone da bandeja reflete o pior alerta não descartado na janela recente de uma hora:

- Verde: nenhum alerta de aviso/crítico visível.
- Âmbar: aviso.
- Vermelho: crítico.

Passar o mouse sobre o ícone mostra quanto foi gravado hoje em uma unidade. Escolha essa unidade em
**Configurações -> Alertas de atividade de gravação -> Unidade mostrada na dica de ferramenta do ícone da bandeja**. **Automático** escolhe
o SSD que contém o Windows; sem ele, o primeiro SSD conectado; sem nenhum SSD, a unidade que
contém o Windows. Uma unidade escolhida que não esteja conectada volta para Automático até retornar. Uma
unidade que não informa nem número de série nem identificador exclusivo não pode ser reconhecida depois de
desconectada, então escolha-a novamente após reconectá-la. Se o banco de dados de monitoramento for redefinido e
a unidade registrada na sua escolha acabar sendo outra unidade, a dica de ferramenta volta para
Automático.

O rótulo SSD/HDD vem do tipo de mídia que o Windows informa. Unidades mais antigas muitas vezes não informam o tipo
de mídia; nesse caso, o monitor usa a velocidade de rotação da unidade e depois pergunta à unidade se ela tem penalidade
de busca (só discos rotativos têm). Sem resposta, uma unidade que o Windows considera rotativa com velocidade
desconhecida é um HDD, e uma unidade NVMe é um SSD. Caso contrário, a unidade é mostrada como **mídia desconhecida**,
em vez de ser presumida como SSD. Um disco fornecido por software, como um disco RAM ou um VHD montado, é
mostrado como **disco virtual**. Assim como os discos rígidos, discos virtuais e unidades de mídia
desconhecida não recebem alertas de volume de gravação ou de durabilidade de SSD, mesmo quando há uma
configuração de alerta salva para elas.

---

## Verificação SMART ao vivo {#live-smart-scan}

Os alertas de erro de controladora têm uma ação de contexto chamada **Executar verificação SMART ao vivo**.

A verificação é somente leitura. Ela combina as evidências disponíveis de:

- Status de integridade, status operacional e detalhes operacionais de `MSFT_PhysicalDisk`.
- Contadores de erro de `MSFT_StorageReliabilityCounter` e a temperatura operacional máxima nominal da
  unidade. O Windows só os retorna a um processo com privilégios elevados, então um painel sem elevação
  os ignora.
- Identidade/status de `Win32_DiskDrive`.
- Página de log SMART/Health `0x02` do NVMe direto, quando disponível.
- A contagem de erros de controladora representada pelo alerta.

Os valores informados pelo Windows e a telemetria SMART direta são mostrados separadamente, cada um identificado com sua
fonte, para que você veja quando eles discordam; um zero medido pela unidade é mostrado como zero. Um valor
que nenhuma fonte informou é mostrado como **Não informado**, em vez de presumido como íntegro, e um disco que nenhuma
fonte consegue localizar é informado como indisponível. A integridade do Windows é associada ao disco pelo número de
disco local e é mostrada como **Não informado** se essa associação for ambígua. Cada consulta ao Windows para de
aguardar resultados após 10 segundos.

Um aviso crítico do NVMe é decodificado em seus sinalizadores. Um aviso que só informa uma temperatura
fora do limite da unidade (quente ou fria demais) é classificado como atenção, porque a unidade se recupera
quando a temperatura volta à faixa nominal; qualquer outro sinalizador é classificado como crítico. Status
operacionais do Windows como mídia com falha, erro de E/S, erro de hardware do dispositivo e não utilizável são classificados como
críticos.

As classificações possíveis do resultado incluem íntegro, atenção, crítico, limitado e indisponível.

### Limitações de USB, RAID e discos virtuais {#usb-raid-and-virtual-disk-limitations}

Muitas pontes USB, controladoras RAID, discos virtuais e alguns drivers de armazenamento não repassam comandos SMART. **Limitado** significa que a telemetria não pôde ser lida; isso não prova que o disco ou a conexão estejam íntegros.

Para erros de controladora recorrentes:

1. Faça backup dos dados importantes.
2. Experimente outro cabo e outra porta.
3. Evite hubs sem alimentação.
4. Verifique a alimentação e a refrigeração do gabinete.
5. Compare o comportamento por meio de uma conexão SATA/NVMe direta, quando possível.
6. Inspecione os eventos do Sistema do Windows para ver se o problema se repete.

---

## Principais solicitações de gravação de aplicativos {#top-application-write-requests}

A tabela de processos responde a qual software está solicitando gravações em arquivos. Ela não atribui cada gravação física no disco a um processo.

As janelas selecionáveis vão do último minuto até o último ano. As entradas `svchost` incluem os nomes dos serviços hospedados quando o Windows os expõe.

Para uma atribuição precisa baseada em ETW, execute o coletor como o serviço LocalSystem instalado ou execute a coleta de desenvolvimento com privilégios elevados. Se a inicialização do ETW falhar, o coletor registra um aviso e usa os contadores cumulativos de E/S de processos do Win32, que também incluem E/S de pipes/dispositivos e, portanto, contam a mais a atividade relacionada ao disco.

Se uma sessão ETW em execução parar sozinha, o coletor percebe na amostra seguinte, registra um erro
no log de eventos de Aplicativo do Windows (fonte **DiskActivityMonitor.Service**), mantém a E/S já
contada e inicia uma nova sessão ETW. A E/S de processos do momento em que a sessão parou até ela ser
substituída não é registrada; o log e o `dam status` informam os dois horários, então a lacuna é identificável. Se o
ETW não puder ser reiniciado, ou parar novamente menos de uma hora após um reinício, o coletor passa a usar os
contadores Win32 até o serviço ser reiniciado e gera o alerta **O rastreamento de gravações por processo passou a usar contadores
Win32**. O `dam status` mostra o modo de rastreamento em uso e a última interrupção.

### Por que tanto é atribuído a "System" {#why-so-much-is-attributed-to-system}

`System` é o próprio kernel do Windows (PID 4), não um aplicativo. Suas gravações são emitidas por componentes
do kernel em nome de toda a máquina:

- o **gerenciador de cache** descarregando páginas que outros aplicativos modificaram,
- atualizações de **metadados e do diário do NTFS** (`$Mft`, `$LogFile`, `$Bitmap`, `$UsnJrnl`),
- o **gerenciador de memória** gravando o `pagefile.sys`,
- **drivers** do modo kernel e drivers de filtro.

Portanto, o nome do processo não identifica o trabalho - o arquivo de destino identifica.

### Quais arquivos um processo gravou {#which-files-a-process-wrote}

Clique no pequeno ícone de informações em uma linha de **Principais solicitações de gravação de aplicativos** para abrir o
detalhamento por arquivo desse processo, ou mova o foco do teclado para o ícone e pressione Enter. Passar o mouse sobre o
ícone apenas mostra a dica de ferramenta. Cada arquivo mostra
sua participação no tamanho, uma classificação (metadados NTFS, arquivo de paginação, hive do
Registro, disco virtual, índice de pesquisa, Defender, log de eventos, cópia de sombra, temporário, log, banco de dados,
caminho de rede) e uma linha explicando o que causa esse tipo de gravação. Abri-lo para `System`
também mostra a explicação do kernel acima.

Os mesmos dados estão disponíveis pela CLI:

```powershell
dam files System --minutes 60 --count 15
```

A atribuição por arquivo requer o coletor ETW e é controlada nas Configurações:

| Configuração | Padrão | Significado |
|---|---|---|
| Registrar quais arquivos cada processo grava | ativado | Chave geral da atribuição por arquivo. |
| Arquivos mantidos por processo / minuto | 15 | Arquivos mais ativos armazenados para cada processo a cada minuto. |
| Mínimo por arquivo (KB/min) | 64 | Arquivos abaixo deste valor em um minuto são incluídos na linha agregada de outros arquivos. |
| Histórico de arquivos (dias) | 30 | As linhas por arquivo são muito mais numerosas, então expiram antes do resumo por processo. Configurável de 1 a 365 dias. |
| Arquivos rastreados na memória | 20000 | Limite superior de arquivos distintos rastreados entre amostras. |
| Linhas carregadas por página | 100 | Linhas de processo/arquivo acrescentadas de cada vez na exibição de todos os discos. Configurável de 25 a 1000. |

Por causa do tamanho mínimo, os arquivos listados geralmente representam a maior parte - não a totalidade - das
gravações lógicas de um processo; a janela informa a participação exata.

### Atividade de arquivos em todos os discos {#file-activity-across-disks}

Selecione **Todos os arquivos** ao lado de **Principais solicitações de gravação de aplicativos** para abrir a mesma exibição de análise de arquivos
em todos os discos monitorados. Todos os discos são selecionados sempre que a exibição é aberta. Use as caixas de seleção
dos discos para manter um disco ou qualquer combinação de discos e use **Selecionar tudo** para restaurar a
exibição completa. Os caminhos de arquivo são registrados pela letra da unidade, então cada letra é oferecida sob a unidade
que a contém agora; uma unidade que não está mais conectada só aparece quando nenhuma unidade conectada usa
as letras dela.

As linhas de arquivos, a rosca de participação dos processos, a linha do tempo de gravação, o resumo por tipo de arquivo, os totais e o texto de cobertura
são todos atualizados a partir da mesma seleção de discos. As linhas agregadas incluem o nome do processo e o volume do disco, para que
quem grava e o destino continuem visíveis. O disco de cada arquivo vem de caminhos normalizados com letra de
unidade; caminhos de rede, caminhos não montados e registros agregados que não podem ser atribuídos a um disco
físico não são incluídos nesta exibição.

Inicialmente, a exibição consulta e renderiza apenas as **Linhas carregadas por página** configuradas. Selecione
**Mostrar mais** para acrescentar a próxima página da classificação sem recriar as linhas já exibidas. O
rodapé informa quantas linhas estão carregadas e se há mais disponíveis. Alterar o filtro de discos
ou o intervalo de tempo faz a lista voltar à primeira página. Os totais dos processos e a linha do tempo continuam agregados
em toda a janela selecionada; o resumo por tipo de arquivo descreve as linhas carregadas até o momento.

### Análises no detalhamento por arquivo {#analytics-in-the-per-file-breakdown}

O botão **Análises** no cabeçalho do detalhamento mostra ou oculta uma faixa de gráficos acima da lista de arquivos:

- **Participação nas gravações por processo** - uma rosca que mostra todos os processos que gravaram durante a janela
  selecionada, com o processo que você abriu destacado e separado. O centro mostra o total, para que
  você veja imediatamente se este processo é o principal responsável pelas gravações ou um secundário.
- **Volume de gravação ao longo do tempo** - as gravações do próprio processo agrupadas ao longo da janela (no máximo 48
  intervalos). Uma única barra alta é um pico; uma fileira uniforme é uma gravação contínua em segundo plano. O
  intervalo mais intenso é destacado.
- **Bytes gravados por tipo de arquivo** - os arquivos rastreados agrupados por extensão. Isso responde "são
  logs, bancos de dados ou arquivos temporários?" sem ler cada caminho.

### Ações das linhas {#row-actions}

Cada linha de arquivo tem quatro ações à direita e o mesmo comando de cópia no menu do botão direito:

| Ícone | Ação | Observações |
|---|---|---|
| Copiar | Copiar caminho completo | Copia o caminho exato para a área de transferência. Também disponível como **Copiar caminho completo** no botão direito. |
| Olho | Acompanhamento ao vivo | Transmite as novas linhas à medida que são gravadas. Desabilitado para extensões binárias. |
| Pasta | Abrir pasta do arquivo | Abre o Explorador de Arquivos com o arquivo selecionado. Desabilitado para caminhos que o Explorador não consegue abrir. |
| Cadeado | Descobrir identificadores abertos | Lista quais processos estão com esse arquivo aberto no momento. |
| Lixeira | Excluir | Pede confirmação e depois informa exatamente por que uma exclusão falhou. |

O **acompanhamento ao vivo** abre o arquivo com acesso compartilhado de leitura/gravação/exclusão, então nunca bloqueia o processo
que está gravando. Ele preenche a exibição com as últimas linhas e depois consulta o arquivo uma vez por segundo. *Seguir* mantém
a linha mais recente visível e *Pausar* congela a exibição sem interromper quem está gravando. Se o arquivo
for truncado ou rotacionado, a exibição recomeça e informa isso. Arquivos cuja extensão está na lista de
binários não são abertos como texto; o visualizador explica o motivo.

A segurança do acompanhamento se baseia em trabalho limitado, não no tamanho total do arquivo. O leitor salta diretamente para o final e
decodifica apenas a janela final configurada, então um log de vários gigabytes não exige ler o
arquivo inteiro. Testes controlados com arquivos esparsos de 1 MiB a 8 GiB mostraram tempo de leitura praticamente constante
com uma janela de 512 KiB (cerca de 1-5 ms após o aquecimento, aproximadamente 3 MiB de alocação gerenciada temporária).
Uma janela de 4 MiB alocou cerca de 24 MiB por leitura, então 512 KiB continua sendo o padrão conservador. A
exibição tem um teto separado de 1 MiB de texto decodificado para arquivos minificados com linhas extremamente longas.

**Excluir** nunca usa a Lixeira. Quando falha, o motivo é classificado, em vez de mostrado
como um erro bruto:

| Resultado | Significado |
|---|---|
| Somente leitura | O arquivo tem o atributo somente leitura. Desmarque-o e tente novamente. |
| Acesso negado | Problema de permissão, propriedade ou elevação. |
| Em uso por outro processo | Outro processo mantém um identificador conflitante. |

Nos dois últimos casos, um botão **Descobrir o que o está bloqueando** executa o Sysinternals Handle e mostra os
processos que mantêm o arquivo aberto, com os PIDs. Sem direitos de administrador, os identificadores de outras contas
ficam invisíveis, e o app informa isso em vez de relatar um enganoso "nada encontrado".

### Sysinternals Handle {#sysinternals-handle}

**Rastrear identificadores abertos**, no rodapé do detalhamento, lista todos os arquivos, chaves e objetos que o processo
tem abertos no momento. Tanto isso quanto a pesquisa de bloqueio por arquivo precisam do `handle.exe`, que o app procura
nesta ordem:

1. Ao lado do banco de dados de monitoramento, em `%ProgramData%\DiskActivityMonitor`.
2. Em qualquer diretório do `PATH`.

Se ele não estiver presente, o app explica o que é e oferece baixá-lo. O download vem
somente do ponto de extremidade HTTPS oficial do Sysinternals
(`https://download.sysinternals.com/files/Handle.zip`); redirecionamentos para qualquer outro host são rejeitados,
somente os executáveis do Handle e o EULA são extraídos, e o resultado é armazenado ao lado do banco de dados.
Nada é instalado no sistema como um todo e nenhuma elevação é necessária.

O Handle só enumera os identificadores de outros usuários quando o próprio Disk Activity Monitor é executado
com privilégios elevados. Cada rastreamento informa se foi executado com elevação, para que um resultado vazio nunca seja mal interpretado.

### Configurações do acompanhamento ao vivo {#live-tail-settings}

| Configuração | Padrão | Significado |
|---|---|---|
| Extensões de arquivos binários | Os padrões de binários, mídia, arquivos compactados e bancos de dados do Yagu | Extensões que o ícone de olho nunca abre como texto. Separadas por ponto e vírgula. |
| Linhas mostradas ao abrir | 200 | Linhas finais carregadas quando o acompanhamento é aberto. |
| Máximo de linhas em buffer | 5000 | Teto de linhas retidas, para que um log movimentado não cresça sem limite. |
| Máximo decodificado por consulta (KiB) | 512 | Limita cada leitura, independentemente do tamanho total do arquivo ou do tamanho do pico de acréscimos. |
| Máximo de texto exibido (KiB) | 1024 | Limita o texto decodificado retido mesmo quando as linhas são extremamente longas. |

**Restaurar extensões padrão** recoloca a lista original. Limpar a caixa totalmente mantém a
lista anterior, em vez de permitir o acompanhamento de qualquer arquivo.

### Tamanho e compactação do banco de dados {#database-size-and-compaction}

O Disk Activity Monitor acompanha o próprio banco de dados e avisa quando ele ultrapassa um limite.

| Configuração | Padrão | Significado |
|---|---|---|
| Avisar acima de (GB) | 1 | Total do banco de dados, do log de gravação antecipada e do índice. Defina como 0 para desabilitar. |
| Repetir aviso após (horas) | 12 | Intervalo mínimo entre avisos repetidos. |

O aviso oferece **Compactar agora**, que faz o checkpoint do log de gravação antecipada e executa um `VACUUM` do
SQLite. Excluir o histórico expirado apenas marca as páginas como reutilizáveis, então um banco de dados que removeu muitos
dados continua grande no disco até ser recriado; a compactação devolve esse espaço. Nenhum histórico é
perdido, mas a recriação bloqueia o coletor brevemente e pode levar minutos em um arquivo grande.

Se o painel estiver minimizado, na bandeja ou sem foco quando o limite for ultrapassado, o
aviso também chega como uma notificação do Windows com um botão **Compactar agora**. A compactação sempre
é executada no painel, e não no processo de curta duração da notificação. Você também pode compactar a
qualquer momento em **Configurações -> Tamanho do banco de dados -> Compactar banco de dados agora**.

---

## Regras de suspensão automática {#auto-suspend-rules}

A suspensão automática congela todos os threads dos processos correspondentes depois que as solicitações lógicas de gravação na hora móvel ultrapassam um limite.

### Criar uma regra {#create-a-rule}

1. Abra as Configurações.
2. Escolha um processo já visto pelo coletor para uma regra por nome, ou procure um
  executável para vincular a regra a esse caminho exato.
3. Defina o limite em GB/hora.
4. Escolha o comportamento:
   - **Confirmar:** pergunta por meio de uma notificação antes de suspender.
  - **Automático:** suspende imediatamente com uma regra de caminho exato e notifica depois. As regras por nome
    só funcionam com confirmação.
5. Salve as regras.

### Suspender a partir de um alerta {#suspend-from-an-alert}

Um alerta sobre um único processo que grava muito oferece um botão **Suspender `<process>`** e um
seletor **Suspender por**: 5 minutos, 15 minutos, 30 minutos, 1 hora ou até você retomá-lo.
O valor pré-selecionado vem de **Suspender por (minutos)** nas Configurações e o padrão é 30
minutos; defina-o como `0` para que as suspensões durem até você retomá-las. A notificação de confirmação
gerada por uma regra de suspensão automática oferece o mesmo seletor.

Quando o intervalo escolhido termina, o app retoma o processo automaticamente e publica uma
notificação. Suspensões escolhidas como "Até eu retomar" nunca são liberadas automaticamente. Se uma
instância não puder ser retomada (por exemplo, acesso negado), ela continua listada, a notificação
informa isso e o app tenta novamente a cada 5 minutos; as instâncias que foram retomadas ou encerradas
saem da lista.

Suspender um processo que já está suspenso, por exemplo a partir de uma notificação mais antiga,
não o suspende uma segunda vez: o Windows conta suspensões aninhadas, e um único Retomar deixaria
o processo congelado. Novas instâncias do mesmo programa são adicionadas à entrada existente, e a
entrada mantém o mais tardio entre o horário de retomada atual e o recém-escolhido ("Até eu retomar" é o
mais tardio). Uma regra de suspensão automática nunca altera uma entrada que já existe. Um processo suspenso por
outra ferramenta é deixado como está e não é listado, então o app nunca retoma uma suspensão que ele não
fez.

### Retomar um processo {#resume-a-process}

O cartão **Processos suspensos** do painel lista todos os processos que este app suspendeu, seja por uma
regra de suspensão automática ou por você. Cada linha mostra a origem, quando o processo foi suspenso e
se ele será retomado em um horário programado ou aguardará você, com um botão **Retomar**; **Retomar todos**
libera todos de uma vez. A mesma lista aparece em Suspensos no momento, nas Configurações, e as
notificações de suspensão têm uma ação **Retomar**.

### Observações de segurança {#safety-notes}

- As regras criadas a partir da lista de processos já vistos correspondem ao nome da imagem do executável e podem afetar
  vários processos com esse nome. As regras criadas por procura correspondem apenas ao caminho do executável selecionado.
- As ações de retomada validam o ID do processo registrado, o horário de criação e o caminho do executável, para que um
  ID de processo reciclado ou um executável com o mesmo nome não seja retomado por engano. Um processo registrado
  só sai da lista depois de ser retomado ou de ter sido encerrado de forma verificável; um que não possa ser verificado
  nem retomado continua listado.
- Se um registro de suspensão mais antigo ou danificado não tiver as identidades exatas, a retomada falha de forma segura e mantém
  o registro, em vez de selecionar um processo pelo nome.
- Se o app suspender um processo, mas não conseguir salvar isso no banco de dados, ele retoma o processo
  novamente e informa isso em uma notificação. Uma regra de suspensão automática cuja tentativa falhou dessa forma ou foi recusada (por exemplo, acesso negado) espera 5 minutos antes de tentar esse processo novamente. Se também não conseguir retomá-lo, a notificação mostra o
  ID do processo; retome-o no Monitor de Recursos (clique com o botão direito > Retomar Processo) ou reinicie-o.
- Suspender processos do sistema, de segurança, de armazenamento ou do shell pode desestabilizar o Windows ou interromper operações de dados.
- A bandeja pode controlar processos comuns do usuário atual. Processos elevados ou de outros usuários podem exigir uma instância da bandeja com privilégios elevados.
- Prefira o modo Confirmar até que a regra tenha sido validada.

---

## Idioma {#language}

O Disk Activity Monitor está disponível em inglês, chinês (simplificado), hindi, espanhol, árabe, francês, bengali, português, russo e indonésio - os dez idiomas mais falados em número total de falantes. O painel, o menu da bandeja, as notificações, os alertas, a linha de comando `dam`, o instalador e este guia estão todos traduzidos. As traduções foram produzidas com auxílio de máquina; informe problemas de redação como issues no GitHub.

- **Padrão:** o app segue o idioma de exibição do Windows. Se o Windows usar um idioma que não está na lista, o app usa o inglês. As variantes regionais correspondem ao seu idioma, então francês (Canadá) usa francês e português (Portugal) usa português.
- **Escolher um idioma:** abra **Configurações -> Idioma** e escolha um. A alteração se aplica imediatamente ao painel aberto, ao menu da bandeja e às notificações seguintes, e é salva para a sua conta do Windows. Escolha **Idioma de exibição do Windows** para voltar a seguir o Windows.
- **Da direita para a esquerda:** em árabe, o layout do painel é espelhado. Os gráficos mantêm o eixo de tempo da esquerda para a direita, e os caminhos de arquivo continuam da esquerda para a direita.
- **Alertas:** o serviço coletor grava o texto de cada alerta quando o gera. Os alertas gerados depois que você muda o idioma usam o novo idioma; os alertas já registrados mantêm o idioma em que foram gravados. Com vários usuários do Windows, o serviço usa o idioma do usuário cujo painel foi iniciado ou mudou de idioma mais recentemente.
- **Linha de comando:** o `dam` usa a sua escolha salva ou, se você não escolheu nenhum, o idioma do Windows. Defina a variável de ambiente `DAM_LANGUAGE` com um código de idioma (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`) para substituí-lo em um shell, por exemplo `$env:DAM_LANGUAGE = 'en'`. Nomes de comandos, opções e a saída JSON nunca são traduzidos.
- **Instalador:** o instalador escolhe automaticamente o idioma de exibição do Windows e só pergunta quando não consegue corresponder a ele.
- **Números e datas** seguem as configurações regionais do Windows em todos os idiomas.

---

## Referência de configurações {#settings-reference}

As configurações do coletor para toda a máquina ficam armazenadas em `%ProgramData%\DiskActivityMonitor\config.json`. O serviço monitora esse arquivo e recarrega as alterações válidas. Arquivos malformados e arquivos maiores que 1 MiB são ignorados, preservando as últimas configurações válidas conhecidas.

| Configuração | Padrão | Significado |
|---|---:|---|
| `sampleIntervalSeconds` | `5` | Intervalo de amostragem do disco físico. |
| `dashboardRefreshSeconds` | `15` | Intervalo de atualização do painel. |
| `retentionDays` | `365` | Idade a partir da qual as amostras por minuto e o histórico de alertas são removidos. |
| `processMinMbPerMinute` | `0.5` | Piso de ruído dos processos, em MB decimais por minuto. |
| `ssdWarnGbPerHour` | `10` | Limite de aviso de uma hora do SSD, em GB decimais. |
| `ssdWarnGbPerDay` | `100` | Limite de aviso de 24 horas do SSD, em GB decimais. |
| `ssdCriticalGbPerDay` | `250` | Limite crítico de 24 horas do SSD, em GB decimais. |
| `processWarnGbPerHour` | `5` | Limite de gravação lógica de um único processo, em GB decimais. |
| `allProcessesWarnGbPerHour` | `20` | Limite de gravação lógica combinada, em GB decimais. |
| `alertCooldownMinutes` | `5` | Intervalo mínimo de repetição para uma regra/escopo. |
| `enableControllerErrorAlerts` | `true` | Monitora o provedor `disk` do log do Sistema, evento 11. |
| `controllerErrorWindowDays` | `14` | Janela de agregação do evento 11. |
| `controllerErrorWarnCount` | `3` | Contagem de aviso da controladora. |
| `controllerErrorCriticalCount` | `10` | Contagem crítica da controladora. |
| `defaultSsdTbw` | `150` | Limite inferior da estimativa usada quando o TBW é desconhecido. |
| `defaultSsdTbwUpper` | `600` | Limite superior da estimativa usada quando o TBW é desconhecido. |
| `diskTbwRatings` | vazio | Valores de TBW inferiores/exatos por disco. |
| `diskTbwRatingsUpper` | vazio | Valores de TBW superiores por disco. |
| `defaultEnduranceAlert` | 1 ano / 20% / 80% | Perfil global: tempo projetado até o limite de durabilidade, durabilidade restante informada pelo SMART e gravações totais como parte do TBW nominal (`enableTbwConsumed`, `tbwConsumedPercent`). |
| `diskEnduranceAlertOverrides` | vazio | Perfis completos por disco que substituem as condições globais de durabilidade. |
| `diskMonitoring` | vazio | Quais unidades são monitoradas: `true` ou `false` por ID da unidade. Para as demais, o tipo decide. Consulte [Unidades monitoradas](#monitored-drives). |
| `diskIdentities` | vazio | Gravado quando uma configuração por unidade ou a unidade da dica de ferramenta da bandeja é salva: a qual unidade física pertence cada ID de disco, para que um novo banco de dados de monitoramento dê o mesmo ID a essa unidade. Os campos que faltarem em um salvamento posterior são mantidos do registro anterior. |
| `highCoveragePercent` | `90` | Cobertura mínima de monitoramento exigida para as projeções de taxa por calendário e de durabilidade. |
| `enduranceCoverageWindowDays` | `7` | Janela móvel de histórico usada para validar as projeções de durabilidade (1-365 dias). |
| `trackFileTargets` | `true` | Chave geral da atribuição por arquivo. |
| `fileTargetsPerProcessPerMinute` | `15` | Arquivos mais ativos armazenados por processo por minuto. |
| `fileTargetMinKbPerMinute` | `64` | Tamanho mínimo por arquivo, em KB decimais, para que um minuto seja armazenado. |
| `fileTargetRetentionDays` | `30` | Idade a partir da qual as linhas por arquivo são removidas (1-365). |
| `fileTargetTrackingLimit` | `20000` | Arquivos distintos rastreados na memória entre amostras. |
| `fileTargetPageSize` | `100` | Linhas acrescentadas por página na atividade de arquivos de todos os discos (25-1000). |
| `databaseSizeWarnGb` | `1` | Avisa quando o banco de dados, o WAL e o índice juntos excedem essa quantidade de GB decimais. `0` desabilita. |
| `databaseSizeAlertCooldownHours` | `12` | Intervalo mínimo entre avisos repetidos de tamanho do banco de dados. |
| `alertLanguage` | Windows | Código do idioma em que o coletor grava o texto dos novos alertas. O painel o define como o idioma escolhido pelo usuário; vazio significa o idioma de exibição do Windows da conta do serviço. |
| `binaryExtensions` | veja abaixo | Extensões que o acompanhamento ao vivo nunca abre como texto. |
| `tailInitialLines` | `200` | Linhas finais carregadas quando um acompanhamento ao vivo é aberto. |
| `tailMaxLines` | `5000` | Máximo de linhas que o acompanhamento ao vivo retém. |
| `tailMaxReadKb` | `512` | Máximo de KiB decodificados por uma leitura inicial ou incremental do acompanhamento. |
| `tailMaxBufferKb` | `1024` | Máximo aproximado de KiB de texto UTF-16 decodificado retido no visualizador. |
| `liveGraphRetentionMinutes` | `15` | Amostras detalhadas do disco físico retidas para o gráfico ao vivo (1-120). |

`binaryExtensions` é uma lista separada por ponto e vírgula, preenchida a partir dos padrões de extensões binárias, ignoradas e de arquivos compactados
do Yagu, então executáveis, mídia, fontes, documentos, bancos de dados, despejos e arquivos compactados são todos
excluídos do acompanhamento ao vivo. Edite-a em **Configurações -> Acompanhamento de arquivo ao vivo**, onde **Restaurar extensões
padrão** devolve a lista original.

Prefira o painel ou a CLI à edição manual. Se for editar o JSON manualmente, mantenha a sintaxe JSON válida e preserve os tipos numéricos/booleanos.

O comportamento da sessão e as preferências de uso da rede ficam armazenados por usuário do Windows em `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json`.

| Configuração | Padrão | Significado |
|---|---:|---|
| `enableNotifications` | `true` | Mostra notificações de alerta na área de trabalho para este usuário. |
| `enableTbwWebLookup` | `true` | Habilita a pesquisa do TBW nominal na Web para este usuário. |
| `suppressTbwOnlineSetupPrompt` | `false` | Suprime o aviso de configuração guiada da pesquisa na inicialização para este usuário. |
| `webSearchProvider` | `serper` | O serviço `serper` ou `google` deste usuário. |
| `tbwLookupMethod` | `FoundryLocal` | Verificação `FoundryLocal` ou análise degradada `SerperOnly`. |
| `tbwLookupModel` | automático | Substituição opcional, por usuário, do modelo do Foundry Local. |
| `autoSuspendRules` | vazio | Regras com permissão para suspender processos na sessão deste usuário. |
| `chartColors` | vazio | Substituições de cor por gráfico e por disco/métrica, no formato `#RRGGBB`. |
| `collapsedPanels` | vazio | IDs dos painéis do painel/configurações que este usuário recolheu. |
| `trayDiskId` | automático | Unidade cujas gravações de hoje a dica de ferramenta da bandeja mostra; vazio significa o SSD que contém o Windows. |
| `trayDiskIdentity` | vazio | Número de série, ID exclusivo, tamanho e modelo dessa unidade quando ela foi escolhida; a escolha é ignorada se a unidade registrada agora em `trayDiskId` a contradisser. |
| `language` | Windows | Código do idioma do painel e da CLI deste usuário (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`); vazio segue o idioma de exibição do Windows. |

Na primeira execução após atualizar de uma versão com configurações para toda a máquina, as preferências de notificação e de pesquisa online são copiadas para o arquivo do usuário atual. As regras legadas de suspensão automática não são importadas; recrie-as deliberadamente no painel de cada usuário.

---

## Guia da linha de comando {#command-line-guide}

Use o auxiliar do repositório durante o desenvolvimento:

```powershell
.\dam.ps1 <command> [options]
```

Os builds instalados ou publicados podem chamar o `dam.exe` diretamente.

### Status e inventário {#status-and-inventory}

```powershell
.\dam.ps1 status
.\dam.ps1 disks
.\dam.ps1 summary --all
.\dam.ps1 summary --disk 0
.\dam.ps1 disks exclude 1
.\dam.ps1 disks include 1
```

`--disk` recebe a coluna **ID** de `dam disks`. Esse ID acompanha a unidade física, então, depois que
unidades são adicionadas, removidas ou renumeradas, ele pode ser diferente do número de disco atual da unidade no
Windows. As unidades que não estão mais conectadas são listadas como **não conectado**.

`dam disks include` [monitora](#monitored-drives) as unidades com os IDs informados, por exemplo um disco
rígido, e `dam disks exclude` deixa de monitorá-las. Uma unidade excluída é listada como **não monitorado**.

O `dam status` também mostra **Rastreio de proc.** (rastreamento de processos): se o coletor atribui a E/S aos processos com
ETW ou com os contadores Win32 alternativos, e desde quando. Depois que a sessão ETW parou sozinha,
**Últ. interrupção** informa o motivo e se o ETW foi reiniciado ou se o coletor passou a usar os
contadores alternativos.

### Atividade de processos {#process-activity}

```powershell
.\dam.ps1 top --minutes 60 --count 15
.\dam.ps1 process Code
.\dam.ps1 trends --range hour --count 24 --disk 0
```

Coloque entre aspas os nomes de processos que contêm espaços.

### Durabilidade {#endurance}

```powershell
.\dam.ps1 endurance --all
.\dam.ps1 endurance --disk 0
```

### Alertas {#alerts}

```powershell
# Outstanding/non-dismissed alerts
.\dam.ps1 alerts

# Include acknowledged/dismissed alerts
.\dam.ps1 alerts --all --count 100 --full

# Acknowledge/dismiss selected records
.\dam.ps1 ack 120 121

# Acknowledge all records
.\dam.ps1 ack --all
```

A CLI mantém o termo histórico **confirmar** (acknowledge, `ack`) para o estado do banco de dados usado pelo descarte no painel.

### Adiar {#snooze}

```powershell
.\dam.ps1 snooze list
.\dam.ps1 snooze process Code 1h
.\dam.ps1 snooze all 30m
.\dam.ps1 snooze clear Code
.\dam.ps1 snooze clear --global
.\dam.ps1 snooze clear --all
```

Exemplos de duração: `30m`, `1h`, `1d`, `1w`.

### Configuração {#configuration}

```powershell
.\dam.ps1 config get
.\dam.ps1 config get ssdWarnGbPerHour
.\dam.ps1 config set ssdWarnGbPerHour 20
```

Altere as preferências de notificação, de pesquisa online e de suspensão automática no painel; elas não são configurações da CLI para toda a máquina.

### Painel ao vivo no terminal {#live-terminal-dashboard}

```powershell
.\dam.ps1 watch --interval 5
```

Pressione `Ctrl+C` para parar de acompanhar.

---

## Arquivos, privacidade e backup {#files-privacy-and-backup}

### Arquivos de toda a máquina {#machine-wide-files}

`%ProgramData%\DiskActivityMonitor\`

| Arquivo | Finalidade |
|---|---|
| `diskactivity.db` | Banco de dados SQLite com discos, agregados por minuto, alertas, adiamentos e o estado dos processos suspensos. |
| `diskactivity.db-wal` / `diskactivity.db-shm` | Arquivos de suporte WAL do SQLite que podem existir enquanto os processos estão ativos. |
| `config.json` | Configuração de toda a máquina. |
| `toast-error.log` | Erros da bandeja/notificações registrados na medida do possível, criado somente quando necessário. |
| `logs\` | Diretório reservado para logs do aplicativo. |

### Arquivos por usuário {#per-user-files}

| Arquivo | Finalidade |
|---|---|
| `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json` | Preferências por usuário de notificação, pesquisa e suspensão automática. |
| `%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json` | Valores de chaves de API protegidos pela DPAPI e o identificador não secreto do Google CSE. |

O instalador fixa os binários do serviço no diretório esperado em Program Files. Ele abre os diretórios com identificadores que não seguem links, rejeita pontos de nova análise com base nos metadados do identificador, mantém a identidade do diretório enquanto aplica a propriedade e as ACLs protegidas e concede aos usuários comuns acesso de leitura/execução apenas ao código do serviço. A instalação e a desinstalação param apenas o executável da bandeja nesse caminho exato. As solicitações ao Foundry Local aceitam somente pontos de extremidade de loopback e não seguem redirecionamentos HTTP nem usam um proxy do sistema. As solicitações de pesquisa com credenciais também rejeitam redirecionamentos, para que os cabeçalhos com chaves de API não atravessem origens. O banco de dados compartilhado em `%ProgramData%` e a configuração da máquina ainda permitem gravações da bandeja/CLI e não são uma barreira à prova de adulteração entre contas locais que não confiam umas nas outras: outro usuário local pode alterar a telemetria ou negar o serviço, mas não pode modificar o código protegido do serviço nem ler os segredos DPAPI de outro usuário. Por isso, as preferências sensíveis de controle de processos e de uso da rede ficam apenas no arquivo por usuário.

### Backup {#backup}

Para obter uma cópia consistente do banco de dados:

1. Pare o serviço `DiskActivityMonitor`.
2. Saia do app da bandeja.
3. Copie todo o diretório `%ProgramData%\DiskActivityMonitor`.
4. Inicie o serviço e a bandeja novamente.

Faça backup também dos arquivos de configurações e de segredos por usuário, se essas preferências devem acompanhar a mesma conta do Windows. As chaves protegidas pela DPAPI geralmente não podem ser movidas para outra conta do Windows; insira as chaves novamente nessa conta.

---

## Solução de problemas {#troubleshooting}

### O painel informa que nenhum disco foi detectado {#dashboard-says-no-disks-are-detected}

- Confirme que o serviço está em execução:

  ```powershell
  Get-Service DiskActivityMonitor
  ```

- Abra `%ProgramData%\DiskActivityMonitor` e confirme que `diskactivity.db` existe.
- Aguarde pelo menos um intervalo de amostragem.
- Reinicie o serviço se um hardware de armazenamento foi adicionado ou removido e não aparece após uma nova verificação.

### Os gráficos estão vazios {#charts-are-empty}

Os intervalos de um minuto precisam de tempo para se acumular. Aguarde vários minutos, selecione o disco esperado e use Atualizar. Verifique o estado do serviço com `dam status`.

### A cobertura de uma unidade está baixa com o serviço em execução {#one-drives-coverage-is-low-while-the-service-is-running}

O serviço não conseguiu ler os contadores de desempenho `PhysicalDisk` dessa unidade durante parte do
período, então esses minutos ficam fora da cobertura e da taxa de gravação da unidade. Procure no log de eventos de
Aplicativo do Windows um aviso da fonte **DiskActivityMonitor.Service** que mencione a
unidade e o erro do contador. Se os contadores continuarem com defeito, recriá-los (`lodctr /R` em um
prompt com privilégios elevados) e reiniciar o serviço pode restaurar as leituras.

### Os totais dos processos estão ausentes ou inesperadamente altos {#process-totals-are-absent-or-unexpectedly-high}

- Instale/execute o coletor como o serviço do Windows para ter acesso elevado ao ETW.
- Quando o ETW não está disponível, os contadores alternativos incluem identificadores que não são de arquivos, como pipes e dispositivos.
- Execute `dam status` e verifique **Rastreio de proc.**: se ele indicar contadores Win32 depois de um alerta
  **O rastreamento de gravações por processo passou a usar contadores Win32**, reinicie o serviço para voltar ao ETW.
- Os totais dos processos são solicitações lógicas, e não gravações físicas no disco.

### Os dados SMART não estão disponíveis {#smart-data-is-unavailable}

- Verifique se o serviço é executado com privilégios elevados/como LocalSystem.
- Camadas de USB, RAID, Espaços de Armazenamento e discos virtuais podem ocultar os dados SMART.
- Experimente uma conexão de armazenamento direta, se for viável.
- Trate Limitado/Indisponível como evidência ausente, e não como um resultado íntegro.

### O alerta de erro de controladora indica o volume errado {#controller-error-alert-names-the-wrong-volume}

Os registros do evento 11 do Windows identificam `HarddiskN`. Os números de discos removíveis/USB podem mudar após uma reconexão. O alerta preserva o caminho de dispositivo original do evento, mas mostra o mapeamento de volume **atual**, e **Executar verificação SMART ao vivo** verifica a unidade conectada a esse número agora. Confira o número do disco e os carimbos de data/hora dos eventos antes de agir.

### A pesquisa online de TBW não funciona {#online-tbw-lookup-cannot-run}

Verifique:

1. **Pesquisar na Web o TBW nominal de cada SSD na inicialização** está selecionado nas configurações do painel deste usuário.
2. O provedor selecionado é o **serper** para novas configurações.
3. Uma chave do Serper está salva na configuração guiada ou `SERPER_API_KEY` está definida.
4. Para **Verificação com Foundry Local**, o Foundry Local e um modelo adequado estão instalados. Se o Foundry
  estiver ausente, use **Instalar o Foundry Local** na janela da pesquisa; isso requer o Gerenciador de Pacotes do Windows (`winget`).
5. Para **Análise de evidências somente com Serper**, o serviço de pesquisa fica fixo no Serper; o Foundry e um modelo local não são necessários.
6. O acesso à Internet permite a API de pesquisa selecionada.

Se nenhum resultado verificado for encontrado, não presuma o valor nominal do modelo mais próximo. Insira manualmente o valor nominal do fabricante quando ele for conhecido.

### As notificações não aparecem {#notifications-do-not-appear}

- Confirme que as notificações estão habilitadas nas configurações do painel deste usuário.
- Verifique as configurações de notificação do Windows e o Assistente de Foco/Não incomodar.
- Confirme que o app da bandeja está em execução.
- Inspecione `%ProgramData%\DiskActivityMonitor\toast-error.log`, se existir.

### A suspensão automática informa acesso negado {#auto-suspend-reports-access-denied}

Provavelmente o processo de destino é executado com privilégios elevados ou em outra conta. Execute a bandeja com privilégios elevados somente se o controle de processos for necessário e o impacto na segurança for compreendido.

### O banco de dados está ocupado ou o WAL está grande {#database-is-busy-or-wal-is-large}

O modo WAL do SQLite permite que o serviço e a bandeja compartilhem dados. O coletor faz checkpoints periodicamente e ao ser encerrado. Feche os leitores e reinicie o serviço para permitir um checkpoint limpo. Não exclua apenas o WAL enquanto houver processos usando o banco de dados.

### Diagnóstico do serviço {#service-diagnostics}

Verificações úteis:

```powershell
Get-Service DiskActivityMonitor
sc.exe query DiskActivityMonitor
.\dam.ps1 status
Get-WinEvent -LogName System -MaxEvents 100 |
  Where-Object ProviderName -eq 'disk'
```

Quando executado de forma interativa, o coletor grava logs estruturados no console. Como Serviço do Windows, as mensagens de hospedagem/ciclo de vida também podem ser inspecionadas no Visualizador de Eventos do Windows, quando disponível.

---

## Desinstalar e redefinir {#uninstall-and-reset}

### Desinstalador do pacote {#packaged-uninstaller}

O desinstalador do pacote pergunta se as configurações devem ser mantidas para uma futura reinstalação. Optar por não
mantê-las remove o `config.json` da máquina e o `user-settings.json` da conta do Windows que executou a desinstalação;
o histórico de monitoramento e as chaves de API protegidas pela DPAPI permanecem. Um instalador posterior detecta as configurações
retidas da máquina ou da conta atual e pergunta se deve reutilizá-las. Os valores existentes são
preservados, enquanto as configurações introduzidas pela versão mais nova recebem os padrões atuais.

### Desinstalação por script {#scripted-uninstall}

Execute com privilégios elevados:

```powershell
.\scripts\uninstall.ps1
```

O script remove o serviço e o atalho de Inicialização e fecha a bandeja. Ele mantém intencionalmente o histórico de monitoramento e as configurações.

### Remover todos os dados {#remove-all-data}

Depois de desinstalar e confirmar que os processos do serviço/bandeja estão parados, exclua:

- `%ProgramData%\DiskActivityMonitor`
- `%LOCALAPPDATA%\DiskActivityMonitor` de cada usuário cujos segredos de pesquisa devem ser removidos

Excluir o diretório de dados remove permanentemente o histórico, os alertas, os adiamentos, a configuração e o estado de suspensão armazenado.

---

## Fluxos de trabalho de desenvolvimento e versão {#developer-and-release-workflows}

### Compilar e testar {#build-and-test}

```powershell
dotnet build .\DiskActivityMonitor.slnx -c Release
dotnet test .\tests\DiskActivityMonitor.Tests\DiskActivityMonitor.Tests.csproj -c Release
```

### Compilar os instaladores {#build-installers}

Compile x64 e x86 com uma única versão e um resumo consolidado:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0
```

Toda execução que não seja de pré-visualização primeiro compila a solução completa e depois executa o conjunto completo de testes.
O fluxo de trabalho para antes do planejamento do Git, da publicação ou da compilação do instalador se alguma dessas etapas falhar.

Pré-visualizar sem alterar arquivos:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -WhatIf
```

Compilar a arquitetura selecionada:

```powershell
.\scripts\build-all-installers.ps1 -Variant x64 -Version 1.5.0
```

### Commit, push e versão {#commit-push-and-release}

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -Commit
.\scripts\build-all-installers.ps1 -Push
```

`-Commit` e `-Push` tentam criar commits focados por área funcional. O script preserva as alterações
que já estiverem preparadas (staged) como o primeiro commit e depois agrupa as alterações restantes por arquivo inteiro. Ele nunca
cria trechos parciais de arquivos automaticamente. Possíveis renomeações ou outras expansões de caminho ambíguas são
mantidas juntas em um commit de versão residual.

Com `-Push`, omitir `-Version` incrementa o número de patch da tag estável local mais recente, da
tag de origin ou da versão do GitHub, incluindo rascunhos (por exemplo, `v1.5.0` vira `v1.5.1`). Passe
`-Version` para substituir essa seleção. Em seguida, o script pergunta se a versão do GitHub deve ser:

- **Draft** (rascunho): enviada para revisão sem publicação oficial.
- **Published** (publicada): publicada oficialmente e marcada como a mais recente.

Para operação autônoma:

```powershell
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Draft
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Published
.\scripts\build-all-installers.ps1 -Push -SkipRelease
```

O compilador de nível mais baixo continua disponível em `installer\build-installer.ps1` para empacotamento direto x64/x86.

### Publicar o site de download autenticado {#publish-the-authenticated-download-site}

O fluxo de publicação no Azure é separado das Versões do GitHub (GitHub Releases):

```powershell
.\scripts\publish-to-azure.ps1 -Version 1.5.0
```

Ele compila os instaladores x64/x86, cria um ZIP portátil x64, envia os artefatos e atualiza cirurgicamente apenas o cartão do Disk Activity Monitor no site estático existente.
