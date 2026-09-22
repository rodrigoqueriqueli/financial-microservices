# Mecanismos de tolerância a falhas em comunicação assíncrona em arquitetura de microsserviços financeiros

**Rodrigo Queriqueli¹\*; Alexandre Leite Rangel²**

1\* Tecnólogo em Análise e Desenvolvimento de Sistemas. FATEC Indaiatuba. rdqueriqueli@gmail.com  
2 Doutor em Ciências. Claretiano Centro Universitário.

---

## Resumo

A construção de sistemas distribuídos financeiros exige arquiteturas resilientes para evitar prejuízos decorrentes de falhas inerentes à comunicação. Diante deste contexto, este trabalho implementou e analisou mecanismos de tolerância a falhas aplicados à comunicação assíncrona orientada a eventos entre microsserviços. Foi conduzida uma pesquisa experimental utilizando uma arquitetura baseada em .NET 10, banco de dados PostgreSQL e mensageria via RabbitMQ, orquestrada em contêineres Docker. A metodologia contemplou a injeção automatizada de falhas, inspirada na engenharia de caos, para simular cenários de indisponibilidade do consumidor, falha no banco de dados, falhas intermitentes, latência de rede e perda de mensagens, com monitoramento contínuo via Prometheus e Grafana. Foram executados doze cenários experimentais, seis com os mecanismos de proteção habilitados (retry com backoff exponencial, Dead Letter Queue e padrão Inbox para idempotência) e seis sem tais mecanismos, sob carga controlada de cinco transações por segundo durante cento e vinte segundos. Os resultados demonstraram que, nos cenários de falha grave, a arquitetura resiliente alcançou taxas de entrega fim-a-fim de 63,35% e 34,78%, contra 20,33% e 16,22% na configuração sem proteção, representando ganhos de 43,02 e 18,56 pontos percentuais, respectivamente. Os mecanismos de retry executaram 691 tentativas de reprocessamento ao longo dos experimentos sem que nenhuma mensagem fosse encaminhada para a Dead Letter Queue, sendo a idempotência garantida pelo padrão Inbox para prevenir duplicidades decorrentes das reentregas. Concluiu-se que a combinação de retry com backoff exponencial, DLQ e idempotência constitui uma estratégia eficaz para proteger a comunicação assíncrona em sistemas financeiros distribuídos, assegurando a integridade dos dados nos cenários de maior degradação.

**Palavras-chave:** resiliência; sistemas distribuídos; mensageria; engenharia de caos; observabilidade.

---

## Introdução

O avanço das tecnologias digitais e a crescente demanda por aplicações de larga escala têm promovido mudanças significativas na forma como os sistemas de software são projetados e desenvolvidos, impulsionando a transição do modelo tradicional monolítico para arquiteturas baseadas em microsserviços (Fowler, 2016).

A arquitetura de microsserviços caracteriza-se por componentes menores, autônomos e fracamente acoplados, em que cada serviço é responsável por uma funcionalidade específica do domínio de negócio. Essa abordagem oferece mais flexibilidade para desenvolver e evoluir sistemas, permitindo implantações independentes, o uso de diferentes tecnologias e uma escalabilidade mais eficiente. Como consequência, as organizações, especialmente aquelas com foco em inovação, conseguem acelerar a entrega de software e responder com mais agilidade às mudanças do mercado (Newman, 2021).

Entretanto, construir sistemas distribuídos resilientes traz desafios importantes relacionados à comunicação entre serviços, à garantia de disponibilidade, à consistência de dados e ao monitoramento do sistema. Além disso, a presença de múltiplos componentes independentes aumenta a complexidade na gestão de falhas e na manutenção da confiabilidade do sistema como um todo (Newman, 2021; Fowler, 2016; Bass et al., 2021). Em contextos críticos, como plataformas financeiras digitais, a indisponibilidade ou perda de dados pode acarretar prejuízos significativos, tornando a resiliência e a tolerância a falhas aspectos essenciais para a continuidade operacional (Kleppmann, 2017). Conforme destacado por Tanenbaum e van Steen (2017), falhas parciais são inerentes a sistemas distribuídos, exigindo que sejam projetados para lidar com tais situações de forma controlada e previsível.

A comunicação entre microsserviços pode ocorrer de forma síncrona, por meio de requisições e respostas, ou de forma assíncrona, orientada a eventos. A abordagem assíncrona, frequentemente implementada por meio de sistemas de mensageria, favorece o desacoplamento entre os componentes, uma vez que o emissor de um evento não precisa conhecer os serviços consumidores. Essa característica contribui para maior escalabilidade e resiliência. Por outro lado, esse modelo também apresenta desafios, especialmente no que diz respeito à garantia de entrega das mensagens, ao tratamento de duplicidades, à ordenação de eventos e à confiabilidade do processamento (Tanenbaum e van Steen, 2017).

Entre os principais desafios associados à comunicação assíncrona, estão a perda de mensagens, falhas no processamento, atrasos na rede, e a indisponibilidade temporária de serviços. Para mitigar esses problemas, torna-se necessária a adoção de práticas arquiteturais orientadas à resiliência, que atuam como mecanismos de proteção nos pontos de integração entre os serviços. Esses padrões têm como objetivo evitar a propagação de falhas, garantindo que problemas em componentes específicos, como serviços de pagamento ou processamento de transações, não se propaguem em cascata, comprometendo o funcionamento do sistema como um todo (Nygard, 2018).

Entre os mecanismos de resiliência mais conhecidos para arquiteturas baseadas em microsserviços, destacam-se o retry, que permite a reexecução de operações diante de falhas transitórias, e o retry com backoff exponencial, que busca reduzir a sobrecarga do sistema ao espaçar progressivamente as tentativas ao longo de períodos de instabilidade (Nygard, 2018). Adicionalmente, o uso de Dead-Letter Queues (DLQ) permite o encaminhamento de mensagens que não puderam ser processadas após um número definido de tentativas. Outro aspecto fundamental é a idempotência no processamento de mensagens. No contexto de sistemas distribuídos, a idempotência é a propriedade que garante que uma operação possa ser executada múltiplas vezes sem que o resultado final seja alterado além da sua primeira aplicação, prevenindo inconsistências críticas (Kleppmann, 2017).

Dessa forma, o problema de pesquisa que este trabalho propõe investigar consiste em responder à seguinte questão: como mecanismos de tolerância a falhas aplicados à comunicação assíncrona entre microsserviços influenciam a confiabilidade e a disponibilidade de sistemas financeiros distribuídos?

A relevância acadêmica dessa pesquisa reside em contribuir para a literatura sobre estudos experimentais que avaliem, de forma comparativa, o impacto de padrões de tolerância a falhas em uma arquitetura de microsserviços que utiliza comunicação assíncrona baseada em mensageria. Ao analisar a implementação dos diferentes mecanismos de proteção em um ambiente controlado, a pesquisa busca fornecer subsídios técnicos úteis para auxiliar desenvolvedores e empresas a projetarem sistemas mais estáveis e preparados para lidar com as falhas que naturalmente ocorrem no ciclo de vida do software (Fowler, 2016; Bass et al., 2021).

Diante do contexto e da problemática explanada, o objetivo geral deste trabalho é implementar e analisar mecanismos de tolerância a falhas em uma arquitetura de microsserviços com comunicação assíncrona baseada em mensageria, aplicada a um cenário de sistema financeiro simulado, avaliando seu impacto na disponibilidade e na confiabilidade do sistema. Para o alcance desse propósito, os objetivos específicos da pesquisa se refletem em: (I) modelar uma arquitetura de microsserviços para simular operações financeiras, definindo domínios isolados para o gerenciamento de contas, o processamento de transações e o processamento de pagamentos; (II) implementar a comunicação assíncrona entre os microsserviços utilizando um broker de mensagens; (III) aplicar padrões arquiteturais de tolerância a falhas nas integrações do sistema, incluindo retentativas (retries com backoff exponencial) e filas de mensagens não processadas (dead letter queues); (IV) simular cenários de falha controlados, incluindo indisponibilidade do consumidor de mensagens, falhas no banco de dados, falhas de comunicação na rede, perda de mensagens e atrasos de processamento que resultem em tempos limite de requisição (timeouts); (V) monitorar o comportamento do sistema por meio de métricas de desempenho e disponibilidade, como latência, throughput e taxa de processamento bem-sucedido das mensagens; (VI) analisar comparativamente o comportamento, a estabilidade e a eficiência do sistema operando com e sem os mecanismos de tolerância a falhas implementados; e (VII) analisar os resultados obtidos e identificar quais estratégias contribuem de forma mais efetiva para a resiliência do sistema.

---

## Material e Métodos

O presente trabalho caracteriza-se por natureza aplicada, com objetivo explicativo, abordagem quantitativa e delineamento experimental. Segundo Gil (2008), no método experimental, os objetos do estudo são submetidos à influência de variáveis específicas, em condições controladas e estabelecidas pelo pesquisador, com o objetivo de observar os efeitos dessas variáveis sobre o objeto de análise.

Foi desenvolvido um ambiente experimental baseado em arquitetura de microsserviços, utilizando o ecossistema .NET 10 e a linguagem C# 14, com o objetivo de representar domínios críticos de um sistema financeiro, incluindo serviços de gerenciamento de contas, processamento de transações e pagamentos.

O estudo de caso implementado simulou o fluxo prático de uma operação financeira. O processo consistiu na requisição de débito no microsserviço de Contas, responsável por validar o saldo e efetuar a dedução. Em caso de sucesso, este serviço emitiu o evento de conta debitada (AccountDebitedEvent), que foi consumido assincronamente pelo microsserviço de Transações para a criação do registro da operação e, em seguida, a publicação do evento de transação criada (TransactionCreatedEvent). Por fim, o microsserviço de Pagamentos consumiu este evento, processando a liquidação e emitindo o evento final da operação (PaymentProcessedEvent). Esse fluxo em cascata garantiu a interdependência e a troca contínua de mensagens necessárias para validar a resiliência do sistema.

Para o desenvolvimento e a execução dos experimentos, utilizou-se a ferramenta Visual Studio Community 2026 (versão 18.6.0). A infraestrutura foi executada localmente em uma máquina hospedeira modelo Lenovo ThinkPad P14s Gen 5, equipada com processador AMD Ryzen 7 PRO 8840HS (3.30 GHz), 32 GB de memória RAM DDR5 (5600 MT/s), placa gráfica AMD Radeon 780M (4 GB) e armazenamento SSD M.2 PCIe Gen4 de 1 TB, operando sob um sistema de 64 bits.

A fim de garantir o isolamento e a reprodutibilidade do ambiente, a infraestrutura da aplicação foi conteinerizada com a plataforma Docker Desktop 4.39.0 com Engine 28.5.2, permitindo a execução controlada dos experimentos em diferentes cenários. Para a persistência de dados, foi utilizado o banco de dados relacional PostgreSQL 18. Cada serviço utilizou seu próprio banco de dados, seguindo o padrão de arquitetura database per service. A comunicação entre os microsserviços foi construída sob o paradigma orientado a eventos (event-driven), estabelecendo uma comunicação assíncrona gerenciada pelo broker de mensagens RabbitMQ 4.2. A arquitetura base desenvolvida para o experimento pode ser observada na Figura 1.

> **Figura 1.** Diagrama da arquitetura de microsserviços financeiros e infraestrutura de mensageria  
> Fonte: Dados originais da pesquisa

### Topologia de mensageria e mecanismos de tolerância a falhas

A topologia de mensageria foi provisionada no broker RabbitMQ com três exchanges de domínio (accounts.exchange, transactions.exchange, payments.exchange), configuradas como tipo topic e com a propriedade de persistência (durable) ativada, garantindo que as regras de roteamento sobrevivam a eventuais reinicializações do contêiner. Para o tratamento de mensagens que falharam no processamento, foram estabelecidas Dead-Letter Exchanges [DLX] do tipo direct (payment-service.dlx, transaction-service.dlx e transaction-service.payment.dlx), assegurando o roteamento exato de eventos com falha para filas de análise específicas. As seis filas provisionadas — três de consumo principal e três Dead-Letter Queues [DLQ] — receberam suporte à persistência (flag durable). Nas filas de consumo principal, os argumentos x-dead-letter-exchange e x-dead-letter-routing-key foram configurados para habilitar o redirecionamento automático de mensagens não processadas para as respectivas DLQ. A Figura 2 ilustra a topologia completa de exchanges, filas e seus vínculos de tolerância a falhas.

> **Figura 2.** Topologia de mensageria do RabbitMQ: exchanges de domínio, Dead-Letter Exchanges (DLX) e filas de consumo com respectivas DLQ, evidenciando os argumentos de configuração de tolerância a falhas  
> Fonte: Dados originais da pesquisa

### Implementação das políticas de resiliência nos consumidores

Para proteger os pontos de integração no sistema, foram codificadas políticas de tolerância a falhas diretamente nos microsserviços consumidores em C# (.NET). A estratégia de retry adotou duas fases: na primeira, retries imediatos (sem intervalo de espera) são executados enquanto a tentativa estiver dentro do limite configurado; na segunda, aplica-se o backoff exponencial, dobrando progressivamente o tempo de espera entre as tentativas. Quando todas as tentativas se esgotam, a mensagem é rejeitada sem requeue (BasicReject com requeue false) e encaminhada definitivamente para a Dead Letter Queue. Os parâmetros de tolerância (immediateRetries, backoffRetries e backoffBaseSeconds) foram carregados a partir de configuração centralizada, permitindo ajuste sem recompilação. As métricas de observabilidade — contagem de retries, sucesso com latência, erros e encaminhamentos para DLQ — foram registradas ao longo de todo o ciclo de processamento. A estrutura de retry foi implementada de forma padronizada em todos os consumidores (AccountDebitedEvent, TransactionCreatedEvent e PaymentProcessedEvent), garantindo comportamento coerente em toda a arquitetura. A Figura 3 apresenta o trecho de código representativo desta implementação.

> **Figura 3.** Implementação do mecanismo de retry com backoff exponencial e fallback para DLQ no consumer de eventos  
> Fonte: Dados originais da pesquisa

Adicionalmente, a garantia de processamento único de transações financeiras foi assegurada pela implementação do padrão de idempotência Inbox (Inbox Pattern). Cada mensagem consumida é identificada univocamente por uma assinatura criptográfica SHA-256, calculada sobre o corpo da mensagem e registrada na tabela ProcessedMessages com um índice UNIQUE, o que impede o reprocessamento e, consequentemente, a duplicidade de liquidação financeira. A Figura 4 apresenta o mecanismo de idempotência implementado.

> **Figura 4.** Mecanismo de idempotência (padrão Inbox) para prevenção de duplicidade de liquidação  
> Fonte: Dados originais da pesquisa

### Procedimento experimental

Para a avaliação prática da arquitetura, os experimentos foram conduzidos por meio da introdução controlada de falhas no ambiente, inspirados nos princípios da engenharia de caos (chaos engineering). O fluxo sequencial das etapas metodológicas deste estudo pode ser observado na Figura 5.

> **Figura 5.** Fluxograma das etapas metodológicas da pesquisa experimental  
> Fonte: Dados originais da pesquisa

A automação e a padronização, englobando a geração de carga de requisições HTTP (Load Generator), a orquestração da linha do tempo do experimento (Run-Experiment) e a injeção controlada de falhas nos contêineres, foram realizadas integralmente por meio de scripts dedicados, desenvolvidos em linguagem PowerShell.

A introdução das falhas ocorreu de forma estritamente parametrizada. O aumento artificial da latência e a perda de mensagens na rede foram simulados por meio da alteração de pacotes diretamente nas interfaces de rede dos contêineres Docker, utilizando o utilitário nativo do Linux Traffic Control com o emulador de rede netem (tc netem). A indisponibilidade do consumidor, as falhas intermitentes no processamento de mensagens e as falhas de acesso ao banco de dados foram geradas interrompendo-se ou pausando-se a execução dos respectivos contêineres por intervalos controlados, via comandos nativos da plataforma (docker pause e docker stop).

Os cenários experimentais foram executados em duas configurações distintas: a primeira com os mecanismos de tolerância a falhas habilitados (retry imediato com duas tentativas, retry com backoff exponencial com quatro tentativas e base de um segundo, e encaminhamento para DLQ após esgotamento) e a segunda com esses mecanismos desabilitados, operando em modo de processamento simples sem recuperação automática. Para cada configuração, foram aplicados seis cenários: (1) linha de base sem injeção de falhas; (2) indisponibilidade do consumidor por quarenta segundos; (3) falha no banco de dados por quarenta segundos; (4) falhas intermitentes com ciclos de pausa de um segundo a cada cinco segundos; (5) latência de rede de dois mil milissegundos; e (6) perda de pacotes de trinta por cento. A carga aplicada em todos os cenários consistiu em cinco transações por segundo durante cento e vinte segundos, totalizando aproximadamente seiscentas requisições por execução.

Durante as simulações, para fins de observabilidade e monitoramento do comportamento do sistema, o registro contínuo dos dados foi realizado por meio das ferramentas Prometheus 3.10 e Grafana 12.0. A coleta de dados concentrou-se nas variáveis dependentes do estudo, que compreenderam o tempo médio de processamento, o número de tentativas de reprocessamento, o volume de mensagens encaminhadas para a DLQ e a taxa de processamento bem-sucedido. A Taxa de Sucesso do Processamento [TSP], métrica primária para avaliação da eficácia da arquitetura, foi calculada pela razão entre o número de mensagens processadas e liquidadas com êxito pelo microsserviço de Pagamentos (Msucesso) e o volume total de mensagens emitidas na linha de base do respectivo modo de operação (Mtotal). Além disso, foram coletadas métricas secundárias, incluindo latência, vazão (throughput) e taxa de erros, oferecendo uma compreensão mais ampla do comportamento do sistema em diferentes cenários de falha e degradação. Após a conclusão dos experimentos, os dados coletados foram analisados por meio de estatísticas descritivas, possibilitando a comparação entre a linha de base e os cenários resilientes.

---

## Resultados e Discussão

Como etapa inicial da fase de experimentação, procedeu-se à execução do cenário de linha de base sem injeção de falhas. A observabilidade confirmou o fluxo estável das mensagens através do broker RabbitMQ, com taxa de sucesso de 100% em ambas as configurações (com e sem mecanismos de resiliência). No cenário baseline com resiliência, foram processadas 483 mensagens com latência mediana (p50) de 23,2 milissegundos e latência de cauda (p99) de 113,3 milissegundos no microsserviço de Transações. No cenário baseline sem resiliência, o throughput e a latência apresentaram valores equivalentes (487 mensagens, p50 de 23,4 ms, p99 de 94,6 ms), confirmando que o overhead dos mecanismos de proteção é desprezível durante operação normal. A Tabela 1 apresenta os resultados consolidados do cenário de linha de base.

> **Tabela 1.** Métricas do cenário baseline (sem injeção de falhas)

| Métrica | COM Resiliência | SEM Resiliência |
|---------|:-:|:-:|
| Mensagens entregues (Payment Service) | 483 | 487 |
| Taxa de Sucesso do Processamento (TSP) | 100% | 100% |
| Latência p50 (Transaction Service) | 23,2 ms | 23,4 ms |
| Latência p99 (Transaction Service) | 113,3 ms | 94,6 ms |
| Throughput | 4,03 msg/s | 4,06 msg/s |
| Retries executados | 0 | 0 |
| Mensagens em DLQ | 0 | 0 |

Fonte: Resultados originais da pesquisa

O registro desta etapa atestou a viabilidade da infraestrutura construída e estabeleceu os parâmetros primários de controle que serviram como comparativo absoluto para mensurar o impacto dos mecanismos de resiliência nos cenários subsequentes de engenharia de caos. O painel de monitoramento ilustrando o comportamento do sistema neste cenário pode ser observado na Figura 6, na qual a taxa de sucesso estabilizou-se em 100%, sem mensagens na DLQ e com throughput uniforme nos três microsserviços. Complementarmente, a Figura 7 detalha a latência de processamento (p50/p90/p99) por serviço, evidenciando a ausência de retentativas e erros durante esta operação normal.

> **Figura 6.** Dashboard Grafana exibindo taxa de sucesso a 100%, ausência de mensagens em DLQ e throughput dos microsserviços durante execução sem injeção de falhas (cenário baseline)  
> **Figura 7.** Dashboard Grafana exibindo latência de processamento (p50/p90/p99) por serviço, com ausência de retries e erros durante operação normal sem falhas injetadas  
> Fonte: Resultados originais da pesquisa

Após a validação da linha de base, procedeu-se à execução dos cenários de injeção controlada de falhas. Cada cenário foi executado duas vezes — uma com os mecanismos de tolerância a falhas habilitados e outra sem esses mecanismos — sob as mesmas condições de carga, permitindo a análise comparativa direta do impacto das estratégias de proteção.

O primeiro cenário de falha simulou a indisponibilidade do consumidor, com a parada completa do microsserviço de Transações por quarenta segundos durante a janela de carga, utilizando o comando docker pause para congelar o contêiner. Este cenário representou a situação real em que um microsserviço se torna indisponível por queda, reinicialização ou sobrecarga, enquanto as mensagens continuam sendo produzidas a montante pelo microsserviço de Contas.

Na configuração com resiliência, durante o período de indisponibilidade, as mensagens se acumularam na fila do broker (RabbitMQ). Ao retornar à operação, o microsserviço de Transações retomou o processamento das mensagens pendentes. Os mecanismos de retry processaram 219 tentativas de reentrega no microsserviço de Transações e 20 no microsserviço de Pagamentos, totalizando 239 retries. Nenhuma mensagem foi encaminhada para a DLQ, evidenciando que todas as falhas transitórias foram recuperadas exclusivamente pelo mecanismo de retry. Ao final da execução, 306 mensagens completaram o fluxo fim-a-fim até o microsserviço de Pagamentos.

Na configuração sem resiliência, as mensagens que chegaram durante o período de indisponibilidade do consumidor foram descartadas sem possibilidade de recuperação. O microsserviço processou apenas as mensagens emitidas após sua reativação, resultando em 99 mensagens entregues ao fim do pipeline. Este comportamento confirma a afirmação de Nygard (2018) de que, na ausência de mecanismos de proteção, falhas em pontos de integração se propagam de forma irrecuperável pelo sistema. A Tabela 2 apresenta a comparação detalhada dos resultados.

> **Tabela 2.** Resultados do cenário de indisponibilidade do consumidor

| Métrica | COM Resiliência | SEM Resiliência |
|---------|:-:|:-:|
| Mensagens entregues (Payment Service) | 306 | 99 |
| TSP (relativo ao baseline) | 63,35% | 20,33% |
| Retries executados | 239 | 0 |
| Mensagens em DLQ | 0 | 0 |
| Latência p99 (Transaction Service) | 2.048 ms | 63,1 ms |
| Throughput (Transaction Service) | 5,99 msg/s | 0 msg/s |

Fonte: Resultados originais da pesquisa

O ganho proporcionado pelos mecanismos de resiliência neste cenário foi de 43,02 pontos percentuais na taxa de entrega fim-a-fim. A latência p99 de 2.048 milissegundos na configuração resiliente reflete o tempo de espera introduzido pelo backoff exponencial (ciclos de 1s, 2s, 4s, 8s), que é o comportamento esperado conforme projetado nos parâmetros de tolerância. O throughput elevado (5,99 msg/s contra a média de 4 msg/s do baseline) no período pós-recuperação indica que o sistema processou as mensagens acumuladas de forma acelerada, comportamento descrito por Kleppmann (2017) como catch-up recovery.

O segundo cenário de falha simulou a indisponibilidade do banco de dados, com a parada do PostgreSQL do microsserviço de Transações por quarenta segundos, utilizando docker pause no contêiner postgres-transaction. Este cenário representou situações reais de failover de banco, esgotamento de conexões ou indisponibilidade temporária do storage.

Na configuração com resiliência, a indisponibilidade do banco de dados impediu a persistência das transações, resultando em erros que ativaram o mecanismo de retry. Foram executadas 448 tentativas de reprocessamento no microsserviço de Transações e 4 no microsserviço de Pagamentos, totalizando 452 retries — o maior volume entre todos os cenários. Novamente, nenhuma mensagem foi encaminhada para a DLQ. Ao final da execução, 168 mensagens completaram o fluxo até o microsserviço de Pagamentos.

Na configuração sem resiliência, o microsserviço de Transações não pôde persistir as operações durante os quarenta segundos de indisponibilidade do banco, e as mensagens consumidas durante esse período foram perdidas sem registro. O resultado final foi de apenas 79 mensagens processadas com êxito no microsserviço de Pagamentos. A Tabela 3 apresenta a comparação detalhada dos resultados deste cenário.

> **Tabela 3.** Resultados do cenário de falha no banco de dados

| Métrica | COM Resiliência | SEM Resiliência |
|---------|:-:|:-:|
| Mensagens entregues (Payment Service) | 168 | 79 |
| TSP (relativo ao baseline) | 34,78% | 16,22% |
| Retries executados | 452 | 0 |
| Mensagens em DLQ | 0 | 0 |
| Latência p99 (Transaction Service) | 2.048 ms | 15,2 ms |
| Throughput (Transaction Service) | 7,71 msg/s | 0 msg/s |

Fonte: Resultados originais da pesquisa

O ganho proporcionado pela resiliência neste cenário foi de 18,56 pontos percentuais. A TSP absoluta foi inferior à do cenário de indisponibilidade do consumidor (34,78% contra 63,35%) porque, diferentemente da pausa do consumidor, a falha no banco de dados provocou erros em cada tentativa individual de processamento durante todo o período de indisponibilidade, consumindo mais rapidamente as tentativas disponíveis no ciclo de retry. Este resultado evidencia que, para falhas persistentes de longa duração, o mecanismo de retry com seis tentativas (duas imediatas + quatro com backoff) pode não ser suficiente para recuperar todas as mensagens antes do esgotamento das tentativas. Conforme Bass et al. (2021), a parametrização dos mecanismos de resiliência deve considerar o tempo médio esperado de recuperação da falha subjacente. O throughput de 7,71 msg/s no microsserviço de Transações — superior ao baseline de 4,03 msg/s — reflete o processamento intensivo das mensagens acumuladas no buffer do broker após a restauração do banco de dados.

O terceiro cenário simulou falhas intermitentes no microsserviço de Transações, por meio de ciclos repetidos de pausa (1 segundo) e retomada (5 segundos) durante quarenta segundos. Ambas as configurações apresentaram desempenho equivalente ao baseline, com TSP de 100% e nenhuma mensagem perdida. Na configuração com resiliência, foram processadas 495 mensagens sem ativação do mecanismo de retry. Na configuração sem resiliência, foram processadas 523 mensagens nas mesmas condições. A Tabela 4 apresenta a comparação detalhada.

> **Tabela 4.** Resultados do cenário de falhas intermitentes

| Métrica | COM Resiliência | SEM Resiliência |
|---------|:-:|:-:|
| Mensagens entregues (Payment Service) | 495 | 523 |
| TSP (relativo ao baseline) | ~100% | ~100% |
| Retries executados | 0 | 0 |
| Mensagens em DLQ | 0 | 0 |
| Latência p50 (Transaction Service) | 8,5 ms | 6,7 ms |
| Latência p99 (Transaction Service) | 55 ms | 104,2 ms |

Fonte: Resultados originais da pesquisa

A ausência de impacto neste cenário se explica pela natureza da comunicação assíncrona mediada pelo broker. Conforme descrito por Tanenbaum e van Steen (2017), os sistemas de mensageria atuam como buffers desacopladores entre produtores e consumidores. Durante os intervalos curtos de pausa (1 segundo), as mensagens permaneceram armazenadas na fila do RabbitMQ e foram processadas normalmente após cada retomada, sem que o consumer sequer percebesse a interrupção como uma falha que exigisse retry.

O quarto cenário introduziu um atraso artificial de 2.000 milissegundos em todas as comunicações de rede do contêiner do RabbitMQ por quarenta segundos, utilizando o utilitário tc netem. Ambas as configurações mantiveram TSP próxima a 100%. Na configuração com resiliência, 454 mensagens foram entregues sem ativação de retries. Na configuração sem resiliência, 532 mensagens foram entregues. A Tabela 5 apresenta a comparação detalhada.

> **Tabela 5.** Resultados do cenário de latência de rede

| Métrica | COM Resiliência | SEM Resiliência |
|---------|:-:|:-:|
| Mensagens entregues (Payment Service) | 454 | 532 |
| TSP (relativo ao baseline) | 94% | ~100% |
| Retries executados | 0 | 0 |
| Mensagens em DLQ | 0 | 0 |
| Latência p50 (Transaction Service) | 30,4 ms | 6,6 ms |
| Latência p99 (Transaction Service) | 173,4 ms | 45,5 ms |

Fonte: Resultados originais da pesquisa

A latência p99 de 173,4 ms na configuração com resiliência — superior ao baseline de 113,3 ms — reflete o impacto direto do atraso de rede na comunicação com o broker. Nenhuma mensagem foi perdida ou necessitou de retry, evidenciando que o protocolo AMQP do RabbitMQ absorveu a latência adicional sem provocar timeouts. A diferença no volume de mensagens entregues (454 vs 532) se deve ao fato de que a latência de rede desacelerou o ritmo de publicação e consumo durante o período de injeção, não a uma perda efetiva de dados.

O quinto cenário simulou a eliminação aleatória de 30% dos pacotes de rede no contêiner do RabbitMQ por quarenta segundos, utilizando tc netem loss. Ambas as configurações apresentaram TSP de 100%, com 501 mensagens entregues na configuração com resiliência e 527 na configuração sem resiliência. A Tabela 6 apresenta a comparação detalhada.

> **Tabela 6.** Resultados do cenário de perda de mensagens na rede

| Métrica | COM Resiliência | SEM Resiliência |
|---------|:-:|:-:|
| Mensagens entregues (Payment Service) | 501 | 527 |
| TSP (relativo ao baseline) | ~100% | ~100% |
| Retries executados | 0 | 0 |
| Mensagens em DLQ | 0 | 0 |
| Latência p50 (Transaction Service) | 7,1 ms | 13,8 ms |
| Latência p99 (Transaction Service) | 52,6 ms | 58,5 ms |

Fonte: Resultados originais da pesquisa

A ausência de impacto significativo da perda de pacotes se deve ao protocolo de transporte utilizado pelo RabbitMQ. O AMQP opera sobre conexões TCP persistentes, que possuem mecanismos nativos de retransmissão e garantia de entrega no nível de transporte (Kleppmann, 2017). Assim, a perda de 30% dos pacotes na camada de rede foi compensada automaticamente pela retransmissão TCP, sem que chegasse a afetar a camada de aplicação. Este resultado confirma que as garantias de entrega do TCP são suficientes para proteger a comunicação intra-cluster contra perdas moderadas de pacotes, e que os mecanismos de resiliência de camada de aplicação (retry/DLQ) são acionados apenas quando a falha supera a capacidade de recuperação da camada de transporte.

### Análise consolidada

A Tabela 7 consolida os resultados de todos os cenários experimentais, permitindo a visualização global do impacto dos mecanismos de tolerância a falhas na taxa de entrega fim-a-fim do sistema financeiro simulado.

> **Tabela 7.** Análise comparativa consolidada: TSP por cenário e modo de operação

| Cenário | TSP COM (%) | TSP SEM (%) | Delta (p.p.) | Retries | DLQ |
|---------|:-:|:-:|:-:|:-:|:-:|
| Baseline | 100 | 100 | 0 | 0 | 0 |
| Indisponibilidade do consumidor | 63,35 | 20,33 | **+43,02** | 239 | 0 |
| Falha no banco de dados | 34,78 | 16,22 | **+18,56** | 452 | 0 |
| Falhas intermitentes | ~100 | ~100 | ~0 | 0 | 0 |
| Latência de rede | 94 | ~100 | ~0 | 0 | 0 |
| Perda de mensagens | ~100 | ~100 | ~0 | 0 | 0 |

Fonte: Resultados originais da pesquisa

A análise dos resultados revelou duas categorias distintas de cenários quanto à eficácia dos mecanismos de tolerância a falhas:

**Cenários de alta severidade** (indisponibilidade do consumidor e falha no banco de dados): Os mecanismos de resiliência proporcionaram ganhos expressivos, com delta de +43,02 e +18,56 pontos percentuais, respectivamente. Nesses cenários, a falha persistiu por um período suficiente para impedir o processamento normal das mensagens, e somente o mecanismo de retry com backoff possibilitou a recuperação parcial após a restauração do componente falhado. Na ausência desses mecanismos, as mensagens foram irreversivelmente perdidas.

**Cenários de baixa severidade** (falhas intermitentes, latência de rede e perda de pacotes): Ambas as configurações apresentaram desempenho equivalente, com TSP próxima a 100%. Nesses cenários, a infraestrutura subjacente (broker RabbitMQ e protocolo TCP) absorveu as perturbações sem que a camada de aplicação necessitasse intervir. Este resultado demonstra que existe um limiar de severidade abaixo do qual os mecanismos de resiliência de camada de aplicação não são acionados, pois as garantias das camadas inferiores da pilha de comunicação já são suficientes.

A Tabela 8 apresenta as métricas secundárias de desempenho consolidadas.

> **Tabela 8.** Métricas secundárias de desempenho: latência e throughput por cenário

| Cenário (COM resiliência) | Latência p50 (ms) | Latência p99 (ms) | Throughput (msg/s) |
|---------|:-:|:-:|:-:|
| Baseline | 23,2 | 113,3 | 4,03 |
| Indisponibilidade do consumidor | 2.048 | 2.048 | 5,99 |
| Falha no banco de dados | 2.048 | 2.048 | 7,71 |
| Falhas intermitentes | 8,5 | 55 | 4,12 |
| Latência de rede | 30,4 | 173,4 | 3,78 |
| Perda de mensagens | 7,1 | 52,6 | 4,18 |

Fonte: Resultados originais da pesquisa

O aumento expressivo da latência nos cenários de alta severidade (p99 de 2.048 ms) constitui o custo operacional dos mecanismos de retry com backoff exponencial. Esse trade-off entre latência e entrega é intencional e alinhado ao princípio de que, em sistemas financeiros, preservar a integridade dos dados é prioritário em relação à velocidade de processamento (Kleppmann, 2017). O throughput elevado nos mesmos cenários (5,99 e 7,71 msg/s) confirma que o sistema é capaz de processar o backlog acumulado em velocidade superior ao regime nominal após a recuperação da falha.

Um aspecto relevante dos resultados é a ausência total de mensagens encaminhadas para a DLQ em todos os cenários experimentais. Este resultado indica que a parametrização dos mecanismos de retry (2 tentativas imediatas + 4 tentativas com backoff de base 1 segundo) foi suficiente para recuperar as falhas transitórias dentro da janela disponível. Conforme Nygard (2018), a DLQ constitui a última linha de defesa do sistema, e sua não ativação indica que os mecanismos anteriores foram eficazes. Em um cenário de produção com falhas de maior duração, seria esperado o encaminhamento de mensagens para a DLQ, validando sua função como rede de segurança.

O padrão de retry com backoff exponencial demonstrou-se o mecanismo mais atuante na recuperação de mensagens, com 691 tentativas de reprocessamento executadas ao longo dos doze cenários experimentais. A combinação dos mecanismos de retry com o padrão de idempotência (Inbox Pattern) garantiu que, mesmo diante das 691 tentativas de reprocessamento, nenhuma transação financeira fosse duplicada. A idempotência atuou como proteção complementar indispensável ao retry: sem ela, cada reentrega de mensagem poderia resultar em um débito ou pagamento duplicado, propriedade essencial no domínio financeiro (Kleppmann, 2017).

A observabilidade contínua via Prometheus e Grafana permitiu a quantificação exata dos efeitos de cada cenário de falha, fornecendo os dados necessários para a análise comparativa. Esse monitoramento atende ao requisito de observabilidade em sistemas distribuídos descrito por Fowler (2016) e Newman (2021) como indispensável para a operação confiável de arquiteturas de microsserviços.

Como limitações do estudo, destacam-se a execução em ambiente local single-node, que não reproduz fielmente as condições de rede de um ambiente de produção distribuído, a duração fixa das falhas injetadas (quarenta segundos), e a carga aplicada (cinco transações por segundo), inferior à volumetria de sistemas financeiros reais. Como oportunidades de aprimoramento, identificam-se a execução em ambiente de nuvem com múltiplos nós, a variação paramétrica da duração e intensidade das falhas, e a avaliação do sistema sob cargas de maior concorrência.

---

## Considerações Finais

O objetivo geral proposto — implementar e analisar mecanismos de tolerância a falhas em uma arquitetura de microsserviços com comunicação assíncrona baseada em mensageria — foi alcançado integralmente. A pesquisa experimental conduzida neste trabalho permitiu quantificar o impacto dos padrões de resiliência na disponibilidade de um sistema financeiro distribuído simulado.

Em relação aos objetivos específicos, as seguintes conclusões foram obtidas:

A modelagem da arquitetura de microsserviços com domínios isolados (objetivo I) e a implementação da comunicação assíncrona via broker RabbitMQ (objetivo II) estabeleceram a base necessária para os experimentos, garantindo o isolamento de responsabilidades conforme preconizado pela literatura.

A aplicação dos padrões de tolerância a falhas (objetivo III) — retry com backoff exponencial, DLQ e idempotência via padrão Inbox — demonstrou eficácia mensurável nos cenários de falha grave. O mecanismo de retry recuperou mensagens que seriam irreversivelmente perdidas na ausência de proteção, com ganhos de até 43 pontos percentuais na taxa de entrega, enquanto a idempotência garantiu a integridade das operações financeiras durante as reentregas.

A simulação de cenários de falha controlados (objetivo IV) foi executada em cinco modalidades distintas de degradação, confirmando que a engenharia de caos constitui uma abordagem viável para avaliação experimental de mecanismos de resiliência.

O monitoramento via Prometheus e Grafana (objetivo V) forneceu as métricas necessárias — latência, throughput, taxa de sucesso, contagem de retries e volume em DLQ — para a avaliação quantitativa do comportamento do sistema.

A análise comparativa (objetivo VI) evidenciou que, nos cenários de indisponibilidade do consumidor e falha no banco de dados, a configuração resiliente entregou, respectivamente, três vezes e duas vezes mais mensagens ao destino final em comparação à configuração sem proteção.

Quanto à identificação das estratégias mais efetivas (objetivo VII), o retry com backoff exponencial destacou-se como o mecanismo de maior impacto prático, sendo responsável pela recuperação de todas as mensagens que teriam sido perdidas nos cenários de alta severidade. A DLQ, embora não tenha sido ativada nos cenários testados, cumpre papel complementar como rede de segurança para falhas que excedam a capacidade de recuperação do retry. A idempotência, por sua vez, assegurou que o reprocessamento inerente ao retry não comprometesse a consistência dos dados financeiros.

Os resultados permitem concluir que a adoção conjunta de retry com backoff exponencial, DLQ e idempotência constitui uma estratégia eficaz e recomendável para proteger a comunicação assíncrona em sistemas financeiros distribuídos, sendo especialmente relevante nos cenários de indisponibilidade prolongada de componentes críticos.

---

## Agradecimento

Agradeço a Deus e à minha família por sempre me apoiarem em minhas decisões, especialmente no que diz respeito ao meu aprimoramento. Sem a compreensão e a paciência de vocês nos momentos em que estive ausente, a entrega deste trabalho não teria sido possível.

---

## Referências

Bass, L.; Clements, P.; Kazman, R. 2021. Software Architecture in Practice. 4ed. Addison-Wesley, Upper Saddle River, NJ, Estados Unidos.

Fowler, S. J. 2016. Production-Ready Microservices: Building Standardized Systems Across an Engineering Organization. O'Reilly Media, Sebastopol, CA, Estados Unidos.

Gil, A. C. 2008. Métodos e técnicas de pesquisa social. 6ed. Atlas, São Paulo, SP, Brasil.

Kleppmann, M. 2017. Designing Data-Intensive Applications: The big ideas behind reliable, scalable, and maintainable systems. O'Reilly Media, Sebastopol, CA, Estados Unidos.

Newman, S. 2021. Building Microservices: Designing Fine-Grained Systems. 2ed. O'Reilly Media, Sebastopol, CA, Estados Unidos.

Nygard, M. T. 2018. Release It!: Design and Deploy Production-Ready Software. 2ed. Pragmatic Bookshelf, Raleigh, NC, Estados Unidos.

Tanenbaum, A. S.; van Steen, M. 2017. Distributed Systems. 3ed. Maarten van Steen, Amsterdã, Holanda.

---

## Apêndice A. Repositório de código-fonte da solução experimental

- Repositório no Github da solução "financial-microservices": https://github.com/rodrigoqueriqueli/financial-microservices
