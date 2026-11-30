# Desempenho — régua medida

Toda decisão de desempenho do TzIsland é comparada com estes números. A rodada anterior provou
por que: o teto de quadros era uma "otimização" sem medição que custou fluidez, e a Etapa 23 terminou
com um "não medido" explícito.

## Como medir

```bash
# recolhido (o estado em que o app passa a maior parte do tempo)
TzIsland.exe --bench 10

# expandido no Início
TzIsland.exe --bench 10 --expanded

# a régua longa (10 min), como no levantamento inicial
TzIsland.exe --bench 600

# no tamanho máximo do modo livre (aceita min, max ou 820x400)
TzIsland.exe --bench 10 --expanded --size max
```

`--size` só mexe na cópia em memória dos ajustes: a medição nunca sobrescreve o layout do usuário.

O modo `--bench` sobe o app completo (serviços, ilha, tique), **não** passa pelo mutex — é uma medição,
não uma segunda instância — e ao final imprime:

```
bench 10s (recolhido · após 3 s) · CPU 0,0% · RAM 99 MB · repouso: p50 6,7 · p95 10,0 ms · 24 quadros (0 longos) · trabalho p95 0,56 ms · 0 consumidor(es): nenhum
bench 10s (expandido · após 1,5 s) · CPU 0,0% · RAM 116 MB · repouso: nenhum quadro (p95 n/d) · abertura: p95 16,7 ms em 122 quadros
```

A medição leva **mais de 1,5 s** que o N pedido: esse primeiro trecho é a abertura, descartada do repouso.
A mesma linha é gravada em `%AppData%\TzIsland\bench.txt` (o app é `WinExe`, então o console nem
sempre está disponível). As três medidas também aparecem no cartão **Diagnóstico** das Configurações e
no relatório copiável (`Ctrl+Shift+M` continua mostrando o medidor de quadro da própria ilha).

- **CPU**: média do processo no intervalo (`TotalProcessorTime` / tempo / núcleos).
- **RAM**: memória privada residente (`PrivateMemorySize64`).
- **p95**: percentil 95 do tempo de quadro entregue pelo vsync (últimos 180 quadros). Depende do monitor
  (60/120/144 Hz) e da carga do DWM: serve para ver engasgo, não para comparar máquinas.
- **trabalho p95**: percentil 95 do tempo gasto **dentro** do passo de animação (molas, tracks, medidores).
  É o número que uma mudança de código muda, e o único comparável entre telas de taxas diferentes.
- **consumidor(es)**: quem está pedindo quadros no fim da janela (`MotionLoop`, `EqBars`, `WaveTrack`…).
  `nenhum` é o estado saudável de repouso; nomes ali explicam de onde vêm os quadros.

## Baseline — 30/11/2026 (Release, 10 s)

`--bench` **descarta a abertura** esperando a ilha assentar: piso de **1,5 s** e, na expandida, o laço de
animação **parar de pedir quadros** (teto de 3 s). Só então zera as estatísticas de quadro e reinicia a base
de CPU. O piso sozinho era curto — em uma das execuções a cascata ainda estava viva aos 1,5 s e o repouso
pegaria os últimos quadros dela. A espera é a mesma nos dois estados: o recolhido também assenta agora (Etapa 36).
A abertura não some: vira “abertura: p95 X ms em N quadros”, porque medir repouso e medir animação são
perguntas diferentes.

| Estado | CPU | RAM privada | p95 repouso | Quadros (10 s) | Abertura p95 |
|---|---|---|---|---|---|
| Recolhido, nada tocando | **0,0%** | **99 MB** | 10,0 ms* | **24** | — |
| Recolhido com mídia tocando | 0,7–2,8% | 94–99 MB | 27–28 ms | 383–665 (até 187 longos) | — |
| Expandido (Início) 760×356 | 0,0% | **116 MB** | — (nenhum) | **0** | 16,7 ms (122 quadros) |
| Expandido 460×240 | 0,0% | 111 MB | — (nenhum) | **0** | 16,3 ms (118 quadros) |
| Expandido 900×520 (29/11) | 0,7–2,0% | 136–138 MB | 25,8 ms** | 0–66** | 32–41 ms (~91) |

\* Os 24 quadros do recolhido ocioso são transições (a mídia parou no meio da janela): o estado final tem
**0 consumidores** e CPU 0,0%. Antes da Etapa 36 eram ~1280 quadros — o LED ativo respirava mesmo invisível.

\*\* Uma das execuções no máximo desenhou **701 quadros** nos 10 s de repouso e p95 25,8 ms, sem se repetir nas
outras — ou havia widget ao vivo animando, ou a tela estava reescalonando. A contagem de quadros é o que diz se
o p95 daquela execução tem amostra: 0 quadros significa “não existe p95”, não “p95 ótimo”.

**Meça com a tela ligada.** Com o monitor dormindo (ou a janela ocluída) o DWM para de apresentar, o vsync para
de entregar quadros e todo p95 vira **250 ms** — o teto do clamp de `dt`. No recolhido o sintoma é o contrário:
**zero** quadros — mas isso só acusa defeito se ainda havia consumidor pedindo quadro; sem consumidor, zero
quadro é o repouso saudável. Nos dois casos de defeito o bench vê
qualquer um dos dois, imprime `AVISO: vsync interrompido … medição inválida`, e a rodada deve ser repetida.

Máquina: Windows x64, .NET 8, build Release. Os números absolutos variam com o hardware, com a tela e com
a carga da máquina; o que vale é a **comparação** antes/depois, na mesma máquina e no mesmo estado.

Três leituras que importam:

- **Recolhido e expandido em repouso não desenham nada** quando não há o que animar (Etapas 19 e 36): o p95 do expandido
  parado **não existe** e o gate dele é outro — `0` quadros, CPU ~0% e RAM. Com widget ao vivo (mídia
  tocando, download) o laço continua e o p95 volta a valer; a contagem de quadros separa os dois casos.
  Quadros contínuos com a ilha aberta e **nada** acontecendo são regressão de energia.
- **A abertura é a métrica comparável de animação** (16,7 ms no padrão, 16,3 ms no mínimo em 30/11; era 36/30
  em 29/11, quando o LED respirava durante a abertura). Ela varia ~10 ms entre execuções: meça três vezes e
  compare a mediana, nunca um valor isolado.
- **Com o espectro rodando o intervalo de quadro sobe (15–28 ms) e o trabalho continua em 0,01 ms.** O app
  não está gastando tempo: quem não apresenta no ritmo é o compositor, e a medição roda ao lado da instância
  normal do app, com o mesmo áudio capturado duas vezes. Antes de tratar isso como regressão, meça com a outra
  instância fechada. Se persistir, o caminho é tirar o espectro do vsync: ele desenha a 30 fps mas mantém o
  laço na taxa do monitor.
- **O baseline de 26/11/2026 (0,5% · 96 MB · 7,5 ms recolhido / 2,2% · 107 MB · 7,4 ms expandido) não serve
  mais**: foi medido em outra condição de tela e **sem descartar a abertura** — o “p95 7,4 ms” do expandido
  era mistura de abertura com repouso e não se reproduz em nenhuma das duas leituras de hoje.

## Tamanhos do modo livre

O modo livre deixa a expandida ir de **460×240** a **900×520**, e a RAM acompanha a área (bitmaps do vidro,
capas, halo, texto rasterizado): 112 MB no mínimo, ~122 MB no padrão e ~142 MB no máximo. O máximo custa
**+20 MB** sobre o padrão — acima da guarda de +10 MB e esperado, porque a área é 1,7× maior. A guarda
continua valendo, mas **por tamanho**: compare 900×520 com 900×520.

A duração da medição também pesa (a subida dilui: 3 s no padrão deram 191 MB, 10 s deram 123 MB), então
compare sempre com a mesma janela de tempo.

## Guarda de regressão

Comparado ao baseline, uma mudança é aceitável se, na mesma máquina, **no mesmo estado e no mesmo tamanho**:

- CPU não subir mais de **0,5 ponto percentual**;
- RAM privada não subir mais de **10 MB**;
- **trabalho p95** por quadro não passar de **2 ms** (o baseline é 0,56 ms; é o número comparável entre máquinas);
- recolhido **em repouso** terminar com **0 consumidores** e no máximo ~50 quadros por 10 s (transições);
  ~1280 quadros era o estado antigo, com o LED respirando escondido. Com mídia tocando o espectro conta
  quadros de propósito — ali o p95 só vale comparado com outra medição também tocando;
- p95 **de abertura** não piorar mais de **10 ms** na mediana de três medições (a variação entre execuções
  é de ~10 ms; valor isolado não serve);
- o expandido em repouso continua com **0 quadros** sem nada tocando — desenhar parado é regressão de
  energia, não de p95.

Acima disso, a mudança precisa de justificativa explícita (ou ser revertida). Meça recolhido **e**
expandido: a maior parte do tempo de vida do app é recolhido, e foi ali que o teto de quadros doeu.

## O que já foi medido nesta rodada

- **Modo economia em bateria** (Etapa 24): em bateria < 20% ou com a economia do Windows, o tique passa
  de 1 s para 4 s, o espectro e o HUD param, e clima/calendário são suspensos. Não altera nenhuma
  animação visível. Medir com `--bench` **na bateria** para ver o ganho real; na tomada o modo fica inativo.
- O baseline acima já inclui as mudanças estruturais da Etapa 23 (captura de vidro em 50%, tique único,
  microfone sob demanda, previews de 1024 px).
