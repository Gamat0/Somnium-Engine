// SPDX-License-Identifier: MIT
#pragma once
#include <stdint.h>

#ifdef SOMNIUM_GRAPHICS_BUILD
#define SG_API extern "C" __declspec(dllexport)
#else
#define SG_API extern "C" __declspec(dllimport)
#endif

// ABI x64 Cdecl. Todas as matrizes são row-major (System.Numerics), vetor à esquerda.
// UV (0,0) fica no canto superior esquerdo. Cores em RGB linear, alfa reto.
struct SGVertex {
    float position[3], normal[3], uv[2], color[4]; // 48 bytes
};
struct SGLight {
    float positionRange[4], colorPower[4]; // xyz e alcance; RGB linear e potência
};
struct SGLocalLight {
    float positionRange[4], colorPower[4], directionCutoff[4], cone[4];
    // directionCutoff.w = cos(meia abertura externa), zero para ponto.
    // |cone.x| = cos(meia abertura interna). Zero indica borda rígida.
    // Positivo usa smoothstep, negativo usa a rampa quadrática.
    // cone.y = força da sombra local de 0 a 1 via sg_lights. Z reservado ao atlas.
    // cone.w = 0 Soft, 1 Hard. Para raio HDRP explícito, use ±(3 + raio em mm),
    // sem arredondar. Sinal positivo para Hard. Permanecem os mesmos 64 bytes.
};
// Registros de mesmo passo da tabela 3D, fora da grade de luzes por bloco.
struct SGSpriteLight {
    float centerRadii[4];     // centro XY mundial, raio interno e externo
    float colorExponent[4];   // RGB linear já ponderado pela potência, expoente radial
    float directionAngles[4]; // eixo XY, meias aberturas interna e externa em radianos
    float ambient[4];         // soma global da camada no primeiro registro do grupo
};
struct SGFrame {
    float viewProjection[16];        // profundidade 0..1
    float eyeTime[4];                // câmera xyz, tempo em segundos
    float backgroundFog[4];          // cor e densidade
    float skyPower[4], ground[4];    // ground.w = 0 exp², -1 exp, 1 + início linear (fim em backgroundFog.w)
    float sunDirection[4], sunPower[4]; // XYZ até o sol. W = (Hard ? 2 : 0) + (1 - força). RGB e potência.
    SGLight lights[4];               // pontos não usados têm potência 0
    float shadow[4];                 // centro XYZ do mapa de sombra e raio (0 desativa)
    float lightDirections[4][4];     // eixo de cada refletor e cosseno do corte (0 = pontual)
};
struct SGVolume {
    float grade[4]; // exposição em EV, contraste, saturação, temperatura
    float lens[4];  // vinheta, distorção, aberração cromática e grão
    float film[4];  // filtro RGB linear, mistura da curva fílmica
    float glare[4]; // intensidade, limiar, raio do bloom e chave geral
};
struct SGVolumeFull {
    SGVolume settings;
    float edge[4];    // cor linear da vinheta, suavidade
    float balance[4]; // balanço verde/magenta, matiz, deslocamento do centro UV
};
// Versão estendida da ABI. Zeros no seletor W mantêm o caminho de cor antigo.
struct SGVolumeGrade {
    SGVolumeFull base;
    float mixRed[4], mixGreen[4], mixBlue[4]; // coeficientes RGB por saída, mixRed.w ativa a matriz
    float splitShadows[4], splitHighlights[4]; // desvio de tom, balanço em shadows.w, ativação em highlights.w
};
// A entrada antiga continua aceitando exatamente o tamanho de SGVolumeGrade.
struct SGVolumeOptics {
    SGVolumeGrade grade;
    float radial[4]{.5f, .5f, 1, 1}; // centro em UV e multiplicadores por eixo
    float bloomTint[4]{1, 1, 1, 1}; // matiz RGB linear e escala da lente
    float grainSettings[4]{}; // resposta à luminância e espaço reservado
};
// A entrada estendida habilita a correção RGBW em grainSettings.y.
// grainSettings.z seleciona a queda pontual. 0 original, 1 pontual, 2 raio de 25 mm.
struct SGVolumeWheels {
    SGVolumeOptics optics;
    float liftGrade[4]{1, 1, 1, 0};
    float gammaGrade[4]{1, 1, 1, 0};
    float gainGrade[4]{1, 1, 1, 0};
};
enum SGFlags : uint32_t {
    SG_Unlit = 1, SG_Alpha = 2, SG_Additive = 4, SG_Overlay = 8, SG_Point = 16,
    SG_Particles = 32, SG_Wrap = 64, SG_CastShadow = 128, SG_AlphaWrite = 256,
    SG_Backdrop = 512, SG_Grid = 1024, SG_Lagoon = 2048, SG_NoReceive = 4096,
    SG_Wireframe = 8192, SG_DebugNormals = 16384, SG_DebugUV = 32768, SG_DebugDepth = 65536,
    SG_DebugAlbedo = 131072, SG_DebugRoughness = 262144, SG_DebugMetal = 524288,
    SG_DetailMaps = 1048576, // incompatível com SG_Particles
    SG_Selected = 2097152,   // máscara de seleção exclusiva da vista de edição
    SG_IgnoreAlpha = 4194304, SG_NormalYUp = 8388608, SG_UnlitEmission = 16777216,
    SG_CullBack = 33554432, SG_CullFront = 67108864, SG_Skybox = 134217728,
    SG_SpriteLit = 268435456, // com SG_Unlit, surface.zw = índice inicial e quantidade de luzes 2D
    SG_ShadowsOnly = 536870912, // sem cor/profundidade de câmera, selecionável no editor
    SG_TwoSidedShadow = 1073741824 // sem descarte de faces no mapa. Ambos usam SG_CastShadow.
};
struct SGDraw {
    uint32_t mesh, texture, flags, program; // textura 0 = branco, programa 0 = padrão
    float world[16];
    float color[4];                  // RGB e opacidade
    float emissionMetal[4];          // emissão RGB e metalness
    float uvTransform[4];            // escala XY e deslocamento XY
    float surface[4];                // rugosidade, recorte alfa, tamanho e vida da partícula
    // Os vetores finais são específicos do tipo de desenho. SG_DetailMaps
    // guarda os IDs como inteiros exatos em float (0 = sem mapa), na ordem
    // normal, rugosidade/metálico, oclusão, emissão. O segundo vetor começa
    // com escala da normal e intensidade da oclusão. Preserva a ABI de 176 B.
    float velocityGravity[4];        // partículas: velocidade XYZ e gravidade Y
    float endColor[4];               // partículas: RGB final e reservado
};
// SG_Alpha faz blend. SG_AlphaWrite restaura escrita de profundidade. SG_Additive soma sem escrita.
// SG_Overlay usa position em espaço de clipe e desliga Z, neblina e iluminação.
// SG_Particles usa position=origem local, normal.x=fase, UV dos cantos do billboard.
// A ordem dos desenhos é a do vetor. Formatos de textura e captura são BGRA8 sRGB.
// Operação bem-sucedida retorna 1; erro retorna 0 e sg_error() na mesma thread.
SG_API void *sg_create(void *hwnd, const wchar_t *shaderDirectory, int forceWarp);
SG_API void sg_destroy(void *context);
SG_API const wchar_t *sg_error();
SG_API const wchar_t *sg_adapter(void *context);
SG_API int sg_resize(void *context, int width, int height);
SG_API int sg_mesh(void *context, int id, const SGVertex *vertices, int vertexCount,
                   const uint32_t *indices, int indexCount);
SG_API int sg_texture(void *context, int id, const uint8_t *bgra, int width, int height, int stride);
SG_API int sg_texture_data(void *context, int id, const uint8_t *bgra, int width, int height, int stride);
SG_API int sg_clear(void *context); // libera meshes e texturas, conservando o dispositivo
SG_API int sg_surface(void *context, int id, const char *source, int bytes);
// Até quatro grafos fundidos no passe de composição. Programa 0 usa o shader original.
SG_API int sg_screen_program(void *context, int id, const char *source, int bytes);
SG_API int sg_screen_passes(void *context, int id, const float *strengths);
SG_API int sg_reload(void *context, const wchar_t *shaderDirectory);
SG_API double sg_gpu_milliseconds(void *context); // último par de timestamps concluído ou -1
SG_API int sg_instancing(void *context, int enabled);
SG_API int sg_frustum(void *context, int enabled); // descarte por câmera no passe de cor
SG_API int sg_culled(void *context); // desenhos fora da câmera no último quadro
// Até 256 fontes. Uma tabela vazia retorna ao caminho direto de SGFrame.
SG_API int sg_lights(void *context, const SGLocalLight *sources, int count);
// Índice original em sg_lights da última câmera desenhada ou -1.
// Slots 0 e 1 = holofotes por prioridade, slot 2 = pontual.
SG_API int sg_shadow_source(void *context, int slot);
SG_API int sg_sprite_lights(void *context, const SGSpriteLight *sources, int count);
SG_API int sg_light_cells(void *context); // pares de fonte e bloco visível
SG_API int sg_batches(void *context, int shadows); // cena com HUD ou todos os lotes de sombra (sol e locais)
SG_API int sg_volume(void *context, const SGVolume *settings); // nulo desativa o pós-processamento
SG_API int sg_volume_full(void *context, const SGVolumeFull *settings);
SG_API int sg_volume_grade(void *context, const SGVolumeGrade *settings);
SG_API int sg_volume_optics(void *context, const SGVolumeOptics *settings);
SG_API int sg_volume_wheels(void *context, const SGVolumeWheels *settings);
SG_API int sg_render(void *context, const SGFrame *frame, const SGDraw *draws, int count, int vsync);
// Uma pilha é enviada em ordem, da base (índice 0) até a oitava sobreposição.
// A base sempre limpa cor e profundidade. Só a última passagem resolve o HDR,
// aplica os efeitos, desenha o HUD e apresenta o quadro. Um novo índice 0
// permite recomeçar após uma falha. sg_render equivale a uma pilha unitária.
SG_API int sg_render_camera(void *context, const SGFrame *frame, const SGDraw *draws,
                            int count, int layer, int layers, int clearDepth, int vsync);
SG_API int sg_capture(void *context, uint8_t *bgra, int width, int height, int stride);
