# Inkventors — Design do jogo

O jogador escreve um substantivo em português e o objeto aparece no mundo. As fases são resolvidas
criando objetos: ajudando NPCs com pedidos (quests) e superando desafios do cenário. Quase toda fase
aceita mais de uma solução.

## Controles
| Tecla | Ação |
|---|---|
| A/D ou ←/→ | andar |
| Espaço | pular |
| W/↑ (perto de escada) | subir |
| Clique | abre o menu do objeto (foto, nome e botões): carregar, entregar ao NPC, alimentar um animal, subir ou descer de montarias; o X ou um clique fora fecha |
| Clique no personagem | menu do personagem: soltar o que está carregando |
| Enter | escrever uma palavra |
| Mouse | o objeto criado segue o cursor; clique para colocar, Esc ou botão direito desfaz |
| Segurar e arrastar (botão esquerdo) | mover um objeto já criado; soltar num lugar proibido devolve ele ao lugar de antes |
| Delete | apagar objetos criados |

Enquanto está sendo posicionado, o objeto fica parado (sem física nem comportamento). Se ele
ficaria dentro do chão, de uma parede, do jogador ou de outro objeto, fica meio transparente e
avermelhado, com um X vermelho por cima, e não pode ser colocado ali. Objetos fixos (escada,
árvore, fogueira) encostam sozinhos na superfície embaixo do cursor; a ponte fica onde for solta
e pode se apoiar nas duas bordas de um vão.

## Ajuda de ortografia
A palavra precisa estar escrita certo para o objeto aparecer, mas o caderno ajuda:

| O jogador escreve | O jogo responde |
|---|---|
| *caxorro*, *cadera*, *foguera* (quase certo) | "Quase! Você quis dizer **cachorro**?" e nada é criado; é preciso escrever de novo |
| *passaro*, *baloes* (certo, sem acento) | o objeto aparece, com "Pássaro! Se escreve p**á**ssaro" |
| *pato*, *bola* (palavra de verdade que o jogo ainda não tem) | "Ainda não sei criar "pato"." (nunca vira *gato* ou *bolo*) |

A sugestão aceita até 1 erro em palavras de até 4 letras, 2 até 8 letras e 3 nas maiores (letra
trocada, sobrando, faltando ou duas invertidas). Trocas que soam igual (ch/x, s/ss/z/ç, c/qu, g/j,
r/rr, h mudo, l/u no fim da sílaba, e/i e o/u no fim) contam meio erro, e letras esquecidas ganham
dos empates (*cadera* é cadeira, não cadela). As palavras de verdade que o jogo não cria ficam em
`Assets/Data/PalavrasComuns.txt`.

## Mecânicas (propriedades dos objetos)
Cada objeto do catálogo (`ArtSource/ObjectCatalog.json`) recebe propriedades. O comportamento vem
delas, não do objeto em si, então uma propriedade nova vale para todos os objetos que a tiverem.

| Propriedade | Efeito | Exemplos |
|---|---|---|
| `carregavel` | o jogador pega com um clique, carrega nas mãos e solta/entrega | maçã, chave, pedra, extintor, balde, tocha, mesa |
| `comida` (+ tipo: fruta, carne, doce, queijo, peixe) | NPCs com fome aceitam; animais vão até ela | maçã, banana, carne, bolo, sorvete, queijo, peixe |
| `escalavel` | escada vista de lado; o jogador encosta nela, fica de frente e sobe com W/S | escada |
| `elastico` | lança quem pula em cima | trampolim, cogumelo |
| `pesado` | aciona placas de pressão, cai rápido | pedra, bigorna, caixa, barril, mesa |
| `ponte` | aparece deitada, ligando as duas bordas de um vão | ponte |
| `apaga_fogo` | apaga fogo ao encostar | gota d'água, extintor, gelo, balde |
| `inflamavel` / `fogo` | fogo queima o que é inflamável; a tocha é fogo que o jogador carrega até o alvo | caixa, árvore, barril, mesa, cadeira / fogueira, tocha |
| `chave` | abre portas trancadas | chave |
| `explosivo` | explode depois de alguns segundos e quebra muros rachados | bomba |
| `corta` | corta troncos e árvores | machado |
| `flutua` | montaria: clique para entrar no cesto; o jogador pilota com A/D e W/S desde o chão (base para futuras montarias e veículos) | balão |
| `animal` | anda sozinho e vai até comida do tipo que gosta (ou recebe da mão do jogador) e come segurando na boca | cachorro e dinossauro (carne), pássaro e macaco (fruta), gato (peixe), rato (queijo), urso (doce) |

## Fases iniciais
| # | Nome | Desafio | Soluções possíveis | Ensina |
|---|---|---|---|---|
| 1 | Primeiros traços | estrela no alto de uma plataforma | escada, caixa, trampolim, cogumelo, dinossauro | escrever e criar |
| 2 | A fazendeira faminta | NPC pede algo para comer | maçã, bolo, carne, queijo | pegar e entregar ao NPC |
| 3 | Fogo na trilha | fogueira bloqueia o caminho | água, extintor, gelo | apagar fogo |
| 4 | O vão | buraco largo no chão | ponte, trampolim, balão | travessia |
| 5 | O portão | portão trancado com muro rachado ao lado | chave; pedra/bigorna/caixa na placa de pressão; bomba no muro | várias soluções |
| 6 | O guardião | cachorro bravo bloqueia a passagem | carne (o cachorro vai comer longe do caminho) | atrair animais |

Cada fase termina ao pegar a estrela. Uma tela de fases mostra as concluídas.

## Cenário de fundo
Montado em código quando a fase começa (`Backdrop`), no mesmo estilo low-poly dos objetos e sem
gastar créditos: céu em degradê, chão até o horizonte, uma faixa de árvores, três camadas de morros
e montanhas cada vez mais longe e nuvens passando. A câmera em perspectiva dá o efeito de
profundidade (as camadas de trás andam mais devagar) e a neblina na cor do horizonte faz o que está
longe sumir no céu. As paredes das pontas da fase são invisíveis e o chão continua além delas.

| Tema | Céu e cores | Enfeites | Fases |
|---|---|---|---|
| Campo | azul claro, morros verdes | árvores redondas | 1, 2, Laboratório |
| Entardecer | laranja e lilás, sol quente | pinheiros esparsos | 3 |
| Montanhas | azul, picos com neve | pinheiros | 4 |
| Floresta | verde azulado | muitos pinheiros | 5, 6 |

## Primeira leva de palavras (onda 1)
**Já existem:** dinossauro, árvore, gota d'água.

**Objetos que o jogador pode escrever (20):** escada, caixa, trampolim, cogumelo, ponte, balão, maçã, bolo,
carne, queijo, extintor, gelo, pedra, bigorna, chave, bomba, machado, cachorro, pássaro, fogueira (também "fogo").

**Peças das fases (3):** portão trancado, muro rachado, estrela.

## Segunda leva (onda 2)
**Objetos novos (12):** gato, rato, macaco, urso, peixe, banana, sorvete, balde, tocha, barril, mesa, cadeira.
Todos usam propriedades que já existiam, então funcionam no Laboratório sem fases novas.

**Personagens:** protagonista (com esqueleto e animações de parado, andar, correr e pular) e a fazendeira (NPC).

## Terceira leva (onda 3)
Escolhida para os pedidos por descrição: cores, sons, usos e categorias bem diferentes entre si.

| Grupo | Objetos |
|---|---|
| Animais (10) | cavalo, vaca, galinha, porco, ovelha, pato, sapo, coelho, tartaruga, elefante |
| Comidas (8) | cenoura, ovo, leite, melancia, uva, morango, pão, milho |
| Objetos (10) | guarda-chuva, corda, pá, ímã, vassoura, regador, martelo, lanterna, bola, cobertor |
| Cenário (6) | cerca, celeiro, poço, flores, arbusto, tronco |
| Veículos (3) | carro, bicicleta, foguete |

Comidas novas trazem tipos novos (`legume`, `grao`, `pao`, `ovo`, `leite`) e os animais comem o que faz
sentido: coelho e cavalo vão atrás de cenoura, galinha, vaca e ovelha de milho, pato de pão, porco,
tartaruga e elefante de fruta. Por enquanto os animais novos não têm esqueleto (andam deslizando) e os
objetos só usam propriedades que já existiam; montar no cavalo, carro, bicicleta e foguete, a bola
quicando, o guarda-chuva planando, o regador e o martelo vêm depois.

**NPCs (3):** feirante, cozinheira e menino, com rig da Meshy e animações de parado, acenar e falar.

## Ondas seguintes (ideias)
corda, lanterna, alavanca, pá, asas, paraquedas, ímã, ventilador, bateria, carrinho de mão, bicicleta,
barco, prancha de surf, peixe, cavalo, fantasma, monstro, abelha, espada, escudo, arco e flecha, baú,
espelho, cama, teia de aranha, planta carnívora.

Ficam para depois porque precisam de sistemas maiores: montaria (cavalo, bicicleta), água com
flutuação (barco, prancha, peixe), feixes de luz (lanterna, espelho), circuitos (bateria, alavanca),
inimigos com IA (fantasma, monstro) e equipamentos no corpo do jogador (asas, paraquedas).
"Fogo", "vento" e "eletricidade" viram efeitos ou objetos concretos (fogueira, ventilador, bateria).
