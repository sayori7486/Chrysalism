# Chrysalism

Chrysalism é um jogo 2D de aventura narrativa desenvolvido em Godot com C#. Explore os cenários, converse com personagens, colete itens, enfrente ondas de inimigos e participe de uma batalha contra o chefe.

## Funcionalidades

- História dividida em prólogo, exploração, combate e cena final.
- Movimento, interação, ataque, dash e habilidade especial.
- Sistema de saves com vários slots e retomada de progresso.
- Ondas de inimigos, itens colecionáveis e encontros com chefes.
- HUD com indicadores de vida, stamina, objetivos e progresso de coleção.
- Controles adaptados para teclado e Android.
- Ferramentas de desenvolvedor disponíveis em builds de depuração.

## Requisitos

- Godot 4.7.2 com suporte a C#/.NET.
- .NET 8 SDK para compilações desktop.
- .NET 9 SDK para compilações Android.

## Como executar

1. Abra o arquivo `project.godot` no Godot 4.7.2 com suporte a C#.
2. Aguarde a geração dos assemblies C#.
3. Execute a cena principal com **F5**, ou execute a cena aberta com **F6**.

Para compilar os scripts C# pela linha de comando:

```powershell
dotnet build "Mundo de Penny.csproj"
```

## Controles

| Ação | Teclas |
| --- | --- |
| Mover | WASD ou setas |
| Interagir | E |
| Atacar | J |
| Habilidade especial | K |
| Dash | Shift |
| Mostrar objetivos | Tab |
| Pausar/voltar | Esc |

No Android, o jogo exibe automaticamente controles de toque: joystick virtual, ataque, habilidade especial, pausa e objetivos.

## Saves e progresso

Ao escolher **Jogar**, os slots vazios aparecem como **+**: selecione um para criar um save e iniciar uma partida. Selecione um slot ocupado para continuar; use o **X** no canto superior direito do slot para apagá-lo. O progresso é salvo automaticamente durante o jogo, ao trocar de cena e antes de voltar ao menu ou sair. Continuar restaura a cena, posição e vida do jogador, além dos itens fixos já coletados nela. As ondas comuns recomeçam do início ao continuar uma cena com combate; um checkpoint ativo retoma a luta contra o chefe, e após derrotá-lo o jogo retoma a interação com Emmi.

## Menus

Durante o jogo, **Esc** abre ou fecha a pausa. O menu de pausa oferece **Opções**, **Menu principal** e **Sair**. Em **Opções**, ajuste volume e tela cheia. No menu principal, **Esc** fecha as telas de opções/créditos.

Em builds de depuração, **F3** abre as ferramentas de desenvolvedor: invencibilidade, stamina infinita, restauração de vida/stamina, spawn de slimes, chefe e itens de teste, reinício por onda, troca de cena, teleporte por coordenadas e controles de diálogo/cutscene. As trocas de cena feitas pelo painel não atualizam o checkpoint do save.

O menu principal oferece **Jogar**, **Opções** e **Sair**. Em **Opções**, é possível ajustar o volume, alternar tela cheia e abrir **Créditos**.

## Conteúdo

- Prólogo, diálogos e cenas de exploração.
- Combate com ataques corpo a corpo, projéteis, dash e habilidade especial carregada por acertos.
- Ondas de inimigos em `outside` e `outside_dark`, com itens colecionáveis distribuídos entre as fases.
- Área escura com estrelas e o chefe Kenopsia.
- Encontro com Emmi após o chefe, cena final e tela de créditos. Nos créditos, Espaço, Enter ou Esc retorna ao menu principal.

## Música

As faixas incluídas no projeto são usadas nestes momentos:

| Faixa | Momento |
| --- | --- |
| `Doll Dance.wav` | Prólogo |
| `Evans Full.wav` | Menu principal |
| `Splatters.wav` | Ondas em `outside` |
| `Death.wav` | Conclusão das ondas |
| `Letting Go Main.wav` | `outside_dark`, antes do chefe |
| `Lurking.wav` | Chefe de `outside_dark` |
| `In Legends.wav` | Game over |
| `I'll be Here (Full).wav` | Cena final |

## Créditos

- Programação: **Caio César**
- Arte: **Rubens Fujimura**
- Diálogos: **Emmily Vitória**

## Créditos e licenças de áudio

**Visual Novel Audio Pack**

Compositor e sound designer: **Tim Reichert**

“I'll be Here” — vocal e letra: **Eliana Z.**

As músicas do pacote usadas neste projeto estão sob a licença **CC BY-NC 4.0**: é necessário dar crédito e o uso é restrito a projetos não comerciais. A licença permite adaptações, mas não o uso comercial das faixas originais ou adaptadas.

- [Creative Commons Attribution-NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/)
- A licença de efeitos de interface e transições do pacote, quando utilizados, é [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

Esta atribuição cobre somente o áudio do Visual Novel Audio Pack; outros recursos do projeto podem ter licenças próprias.
