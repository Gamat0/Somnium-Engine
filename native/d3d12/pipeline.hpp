// SPDX-License-Identifier: MIT
#pragma once
#include "Renderer.h"
#include "device.hpp"

namespace somnium::graphics {
constexpr DXGI_FORMAT swapFormat = DXGI_FORMAT_B8G8R8A8_UNORM;
constexpr DXGI_FORMAT srgb = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
constexpr DXGI_FORMAT linearFormat = DXGI_FORMAT_R16G16B16A16_FLOAT;
constexpr DXGI_FORMAT depthFormat = DXGI_FORMAT_D32_FLOAT;
constexpr UINT shadowSize = 1024;
enum Pass { Opaque, Blend, BlendDepth, Add, Overlay, Shadow, LocalShadow, Wireframe, Selection, Hud, Extract, BlurX, BlurY, Composite, PassCount };

inline Pass passOf(uint32_t flags) {
    if (flags & SG_Overlay)
        return Overlay;
    if (flags & SG_Wireframe)
        return Wireframe;
    if (flags & SG_Additive)
        return Add;
    if (flags & SG_Alpha)
        return (flags & SG_AlphaWrite) ? BlendDepth : Blend;
    return Opaque;
}

// As variantes usam os mesmos bytecodes. Só criar a variante de uma face
// quando um material realmente a utilizar, inclusive nos grafos de superfície.
struct RasterStates {
    ComPtr<ID3D12PipelineState> both, back, front;
    ComPtr<ID3DBlob> vertex, pixel;
};

struct Pipeline {
    ComPtr<ID3D12RootSignature> root;
    RasterStates states[PassCount];
    RasterStates projected[Add+1];
    ComPtr<ID3DBlob> baseVertex, screenVertex;
    UINT samples = 1;

    void chooseSamples(ID3D12Device *device) {
        D3D12_FEATURE_DATA_FORMAT_SUPPORT support{linearFormat, {}, {}};
        if (FAILED(device->CheckFeatureSupport(D3D12_FEATURE_FORMAT_SUPPORT, &support, sizeof(support))) ||
            !(support.Support1 & D3D12_FORMAT_SUPPORT1_MULTISAMPLE_RESOLVE))
            return;
        for (auto format : {linearFormat, depthFormat}) {
            D3D12_FEATURE_DATA_MULTISAMPLE_QUALITY_LEVELS quality{format, 4, {}, 0};
            if (FAILED(device->CheckFeatureSupport(D3D12_FEATURE_MULTISAMPLE_QUALITY_LEVELS, &quality,
                                                   sizeof(quality))) || !quality.NumQualityLevels)
                return;
        }
        samples = 4;
    }

    void initialize(ID3D12Device *device, const std::wstring &directory) {
        const auto file = directory + L"\\Scene.hlsl";
        auto vertex = compile(file, "VSMain", "vs_5_0");
        auto fragment = compile(file, "PSNoLocalShadows", "ps_5_0");
        auto litFragment = compile(file, "PSMain", "ps_5_0");
        auto selection = compile(file, "PSSelection", "ps_5_0");
        auto shadowVertex = compile(file, "VSShadow", "vs_5_0");
        auto shadowFragment = compile(file, "PSShadow", "ps_5_0");
        constexpr UINT views = 7; // base, sombra, brilho, normais, metal/rugosidade, oclusão, emissão
        D3D12_ROOT_PARAMETER params[7+views]{};
        D3D12_DESCRIPTOR_RANGE ranges[views]{};
        for (UINT i = 0; i < views; ++i) {
            if (i < 2) {
                params[i].ParameterType = D3D12_ROOT_PARAMETER_TYPE_CBV;
                params[i].Descriptor.ShaderRegister = i;
                params[i].ShaderVisibility = D3D12_SHADER_VISIBILITY_ALL;
            }
            ranges[i] = {D3D12_DESCRIPTOR_RANGE_TYPE_SRV, 1, i, 0, 0};
            params[2 + i].ParameterType = D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE;
            params[2 + i].DescriptorTable = {1, &ranges[i]};
            params[2 + i].ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
        }
        for(UINT i=0;i<2;i++){
            auto &p=params[2+views+i];
            p.ParameterType=D3D12_ROOT_PARAMETER_TYPE_SRV;
            p.Descriptor.ShaderRegister=views+i;
            p.ShaderVisibility=D3D12_SHADER_VISIBILITY_PIXEL;
        }
        // Manter os índices dos programas de superfície e de composição.
        D3D12_DESCRIPTOR_RANGE atlas{D3D12_DESCRIPTOR_RANGE_TYPE_SRV,1,9,0,0};
        params[11].ParameterType=D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE;
        params[11].DescriptorTable={1,&atlas};
        params[11].ShaderVisibility=D3D12_SHADER_VISIBILITY_PIXEL;
        params[12].ParameterType=D3D12_ROOT_PARAMETER_TYPE_CBV;
        params[12].Descriptor.ShaderRegister=2;
        params[12].ShaderVisibility=D3D12_SHADER_VISIBILITY_ALL;
        params[13].ParameterType=D3D12_ROOT_PARAMETER_TYPE_32BIT_CONSTANTS;
        params[13].Constants={3,0,1};
        params[13].ShaderVisibility=D3D12_SHADER_VISIBILITY_VERTEX;
        D3D12_STATIC_SAMPLER_DESC samplers[4]{};
        for (UINT i = 0; i < 4; ++i) {
            auto &s = samplers[i];
            s.Filter = D3D12_FILTER_ANISOTROPIC;
            if (i == 2)
                s.Filter = D3D12_FILTER_MIN_MAG_MIP_POINT;
            if (i == 3)
                s.Filter = D3D12_FILTER_COMPARISON_MIN_MAG_LINEAR_MIP_POINT;
            s.AddressU = s.AddressV = s.AddressW =
                i == 1 ? D3D12_TEXTURE_ADDRESS_MODE_WRAP : D3D12_TEXTURE_ADDRESS_MODE_CLAMP;
            s.MaxAnisotropy = i < 2 ? 8 : 1;
            s.ComparisonFunc = D3D12_COMPARISON_FUNC_LESS_EQUAL;
            s.MaxLOD = D3D12_FLOAT32_MAX;
            s.ShaderRegister = i;
            s.ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
        }
        D3D12_ROOT_SIGNATURE_DESC sig{UINT(std::size(params)), params, 4, samplers,
                                        D3D12_ROOT_SIGNATURE_FLAG_ALLOW_INPUT_ASSEMBLER_INPUT_LAYOUT};
        ComPtr<ID3DBlob> blob, error;
        check(D3D12SerializeRootSignature(&sig, D3D_ROOT_SIGNATURE_VERSION_1, &blob, &error),
              "D3D12SerializeRootSignature");
        check(device->CreateRootSignature(0, blob->GetBufferPointer(), blob->GetBufferSize(),
                                           IID_PPV_ARGS(&root)), "CreateRootSignature");
        baseVertex = vertex;
        // Guardar o bytecode sem criar PSOs até a câmera usar o atlas.
        for (auto &state : projected) state = {{}, {}, {}, vertex, litFragment};
        for (int i = 0; i < Extract; ++i) {
            const bool shadow=i==Shadow || i==LocalShadow;
            states[i] = geometry(device, i, shadow ? shadowVertex : vertex,
                                 shadow ? shadowFragment : i == Selection ? selection : fragment);
        }
        screenVertex = compile(file, "VSScreen", "vs_5_0");
        const char *effects[] = {"PSExtract", "PSBlurX", "PSBlurY", "PSComposite"};
        for (int i = Extract; i < PassCount; ++i)
            states[i].both = create(device, i, screenVertex, compile(file, effects[i - Extract], "ps_5_0"));
    }

    RasterStates geometry(ID3D12Device *device, int pass, const ComPtr<ID3DBlob> &vs,
                          const ComPtr<ID3DBlob> &ps) const {
        return {create(device, pass, vs, ps), {}, {}, vs, ps};
    }

    ID3D12PipelineState *raster(ID3D12Device *device, Pass pass, RasterStates &variants,
                                uint32_t cull) const {
        if (!cull) {
            if (!variants.both) variants.both=create(device,pass,variants.vertex,variants.pixel);
            return variants.both.Get();
        }
        const bool back = cull == SG_CullBack;
        auto &state = back ? variants.back : variants.front;
        if (!state)
            state = create(device, pass, variants.vertex, variants.pixel,
                           back ? D3D12_CULL_MODE_BACK : D3D12_CULL_MODE_FRONT);
        return state.Get();
    }

    ComPtr<ID3D12PipelineState> create(ID3D12Device *device, int i,
                                        const ComPtr<ID3DBlob> &vs, const ComPtr<ID3DBlob> &ps,
                                        D3D12_CULL_MODE cull = D3D12_CULL_MODE_NONE) const {
        const bool shadow = i == Shadow || i == LocalShadow;
        const D3D12_INPUT_ELEMENT_DESC input[] = {
            {"POSITION", 0, DXGI_FORMAT_R32G32B32_FLOAT, 0, 0, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0},
            {"NORMAL", 0, DXGI_FORMAT_R32G32B32_FLOAT, 0, 12, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0},
            {"TEXCOORD", 0, DXGI_FORMAT_R32G32_FLOAT, 0, 24, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0},
            {"COLOR", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 32, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0},
            // O slot 1 aponta para a mesma região de upload que alimenta b1.
            {"INSTANCE",0,DXGI_FORMAT_R32G32B32A32_FLOAT,1,16,D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA,1},
            {"INSTANCE",1,DXGI_FORMAT_R32G32B32A32_FLOAT,1,32,D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA,1},
            {"INSTANCE",2,DXGI_FORMAT_R32G32B32A32_FLOAT,1,48,D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA,1},
            {"INSTANCE",3,DXGI_FORMAT_R32G32B32A32_FLOAT,1,64,D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA,1},
            {"INSTANCE",4,DXGI_FORMAT_R32G32B32A32_FLOAT,1,80,D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA,1},
            {"INSTANCE",5,DXGI_FORMAT_R32G32B32A32_FLOAT,1,112,D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA,1}};
        D3D12_GRAPHICS_PIPELINE_STATE_DESC d{};
        d.pRootSignature = root.Get();
        if (i < Extract)
            d.InputLayout = {input, UINT(std::size(input))};
        d.VS = {vs->GetBufferPointer(), vs->GetBufferSize()};
        d.PS = {ps->GetBufferPointer(), ps->GetBufferSize()};
        d.PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE;
        d.RasterizerState.FillMode = i == Wireframe ? D3D12_FILL_MODE_WIREFRAME : D3D12_FILL_MODE_SOLID;
        d.RasterizerState.DepthBias = i == Wireframe ? -2 : 0;
        // A face externa da Somnium é anti-horária. A transformação espelhada
        // já troca as flags no emissor dos desenhos, antes do agrupamento.
        d.RasterizerState.FrontCounterClockwise = TRUE;
        d.RasterizerState.CullMode = cull;
        d.RasterizerState.DepthClipEnable = TRUE;
        d.DepthStencilState.DepthEnable = i != Overlay && i < Hud;
        d.DepthStencilState.DepthFunc = i==LocalShadow ? D3D12_COMPARISON_FUNC_GREATER_EQUAL
                                                       : D3D12_COMPARISON_FUNC_LESS_EQUAL;
        d.DepthStencilState.DepthWriteMask = i == Opaque || i == Wireframe || i == BlendDepth || shadow
                                                 ? D3D12_DEPTH_WRITE_MASK_ALL
                                                 : D3D12_DEPTH_WRITE_MASK_ZERO;
        auto &blend = d.BlendState.RenderTarget[0];
        blend.RenderTargetWriteMask = i == Selection ? D3D12_COLOR_WRITE_ENABLE_ALPHA : D3D12_COLOR_WRITE_ENABLE_ALL;
        blend.BlendEnable = i != Opaque && !shadow && i != Selection && i < Extract;
        blend.SrcBlend = D3D12_BLEND_SRC_ALPHA;
        blend.DestBlend = i == Add ? D3D12_BLEND_ONE : D3D12_BLEND_INV_SRC_ALPHA;
        blend.SrcBlendAlpha = D3D12_BLEND_ONE;
        blend.DestBlendAlpha = D3D12_BLEND_INV_SRC_ALPHA;
        blend.BlendOp = blend.BlendOpAlpha = D3D12_BLEND_OP_ADD;
        d.SampleMask = UINT_MAX;
        d.SampleDesc.Count = shadow || i >= Hud ? 1 : samples;
        d.NumRenderTargets = shadow ? 0 : 1;
        d.RTVFormats[0] = shadow ? DXGI_FORMAT_UNKNOWN : (i == Hud || i == Composite ? srgb : linearFormat);
        d.DSVFormat = i >= Hud ? DXGI_FORMAT_UNKNOWN : depthFormat;
        ComPtr<ID3D12PipelineState> state;
        check(device->CreateGraphicsPipelineState(&d, IID_PPV_ARGS(&state)),
              "CreateGraphicsPipelineState");
        return state;
    }
};

inline ComPtr<ID3DBlob> compileGraph(const char *source, size_t length, const char *name, const char *entry) {
    require(source && length > 0 && length <= 1024 * 1024, "Tamanho de shader inválido.");
    ComPtr<ID3DBlob> ps, diagnostics;
    const auto status = D3DCompile(source, length, name, nullptr, nullptr, entry, "ps_5_0",
                                   D3DCOMPILE_ENABLE_STRICTNESS | D3DCOMPILE_OPTIMIZATION_LEVEL3,
                                   0, &ps, &diagnostics);
    if (FAILED(status) && diagnostics)
        throw std::runtime_error(static_cast<const char *>(diagnostics->GetBufferPointer()));
    check(status, name);
    return ps;
}

struct SurfaceProgram {
    RasterStates stages[3];

    void build(ID3D12Device *device, const Pipeline &pipeline, const char *source, size_t length) {
        auto ps = compileGraph(source, length, "Material.hlsl", "PSMain");
        for (int i = Opaque; i <= BlendDepth; ++i)
            stages[i] = pipeline.geometry(device, i, pipeline.baseVertex, ps);
    }
};
} // namespace somnium::graphics
