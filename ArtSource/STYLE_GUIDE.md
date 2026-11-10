# Inkventors — Guia de estilo (low-poly limpo)

Todo objeto do jogo precisa seguir este estilo. Nada fora dele entra no jogo.
Referências oficiais: `StyleRefs/dinossauro.png`, `StyleRefs/arvore.png`, `StyleRefs/gota_dagua.png`.

## Visual
- **Low-poly limpo**: facetas grandes e planas, sombreado chapado por face, arestas nítidas.
- **Sem textura de papel**, sem linhas brancas nas dobras, sem contorno.
- **Cores saturadas mas naturais**, 2–4 tons por objeto (variação de tom entre facetas).
- **Não infantilizado**: proporções estilizadas, mas não "fofas". Pensar em jogo para público geral.
- Animais têm olhos naturais do próprio bicho (sem olhos de desenho colados). Objetos inanimados **não têm rosto**.
- Nunca copiar personagens existentes.

O que foi rejeitado (não repetir): `StyleTest/rejeitado_fofo/` — papercraft com textura de cartolina, olhos de adesivo e proporções de bebê.

## Pipeline de geração (Meshy)
1. **Imagem**: `meshy_image_to_image`, modelo `nano-banana-2`, referências = as 3 imagens de `StyleRefs/`.
   - Fundo **cinza claro sólido**. **Não** usar `remove_background` (apaga partes claras do objeto).
2. **3D**: `meshy_image_to_3d` com `input_task_id` da imagem, `model_type: smart-topology`, `ai_model: meshy-t2`, `target_polycount` ~3000 (objetos simples ~1500), `texture_model: meshy-n1`, `target_formats: ["glb"]`.
3. Baixar o GLB para `Assets/Art/Objects/<palavra>/<palavra>.glb` (textura solta vai para `ArtSource/Textures/`).
4. Unity: menu **Inkventors → Build Object Prefabs** (aplica o shader `Inkventors/FlatLit` compartilhado, normaliza a altura e adiciona física).

### Prompt base (trocar `<OBJETO>` e `<CORES>`)
> A single `<OBJETO>` in the exact same clean low-poly 3D style as the references: large flat-shaded polygon facets, crisp edges, no outlines, no paper texture, saturated natural colors (`<CORES>`), stylized but not childish. Full object, front three-quarter view, centered, plain solid light grey background, soft studio lighting, no text, no pedestal, no ground.

## Custo por objeto
~6 (imagem) + 15 (3D texturizado) = **~21 créditos**.
