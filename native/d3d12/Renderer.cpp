// SPDX-License-Identifier: MIT
#include "pipeline.hpp"
#include "queue.hpp"
#include "mips.hpp"
#include "light_grid.hpp"
#include "frustum.hpp"
#include "local_shadows.hpp"
#include <bit>
#include <cstddef>
#include <cstring>
#include <unordered_map>

namespace somnium::graphics {
static_assert(sizeof(SGVertex) == 48 && sizeof(SGFrame) == 368 && sizeof(SGDraw) == 176);
static_assert(sizeof(SGSpriteLight) == sizeof(SGLocalLight));
static_assert(offsetof(SGDraw, world)==16 && offsetof(SGDraw,color)==80 && offsetof(SGDraw,uvTransform)==112);
// Agrupa somente vizinhos compatíveis. Transformação, cor e UV variam por
// instância. Transparência, partículas, HUD e a ordem do autor são preservados.
static bool compatible(const SGDraw &a,const SGDraw &b) {
    return a.mesh==b.mesh && a.texture==b.texture && a.flags==b.flags && a.program==b.program
        && !std::memcmp(a.emissionMetal,b.emissionMetal,sizeof(a.emissionMetal))
        && (!(a.flags & SG_DetailMaps) ||
            (!std::memcmp(a.velocityGravity,b.velocityGravity,sizeof(a.velocityGravity)) &&
             !std::memcmp(a.endColor,b.endColor,sizeof(a.endColor))))
        && !std::memcmp(a.surface,b.surface,sizeof(a.surface));
}
// VSShadow recebe matriz, UV e opacidade por instância. PSShadow usa apenas
// a textura de base, o recorte e os modos de amostragem. Variações de metal,
// rugosidade ou programa de cor não precisam dividir os lotes do atlas.
static bool compatibleLocalCaster(const SGDraw &a,const SGDraw &b) {
    return a.mesh==b.mesh && a.texture==b.texture && a.flags==b.flags &&
           a.surface[1]==b.surface[1];
}
constexpr UINT shadowIndex = 8192;
constexpr UINT colorIndex = shadowIndex + 1, glowIndex = colorIndex + 1;
constexpr UINT localAtlasIndex = glowIndex + 2;
constexpr UINT drawBytes = D3D12_CONSTANT_BUFFER_DATA_PLACEMENT_ALIGNMENT;
constexpr UINT sceneBytes = sizeof(SGFrame) + sizeof(SGVolumeWheels) + 16 * sizeof(float);
constexpr UINT frameBytes = ((sceneBytes + drawBytes - 1) / drawBytes) * drawBytes;
static_assert(sizeof(SGVolumeGrade) == 11 * 16 && sizeof(SGVolumeOptics) == 14 * 16 &&
              sizeof(SGVolumeWheels) == 17 * 16 && frameBytes == 768);
constexpr auto sampling = D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE;
constexpr auto meshRead = D3D12_RESOURCE_STATE_VERTEX_AND_CONSTANT_BUFFER | D3D12_RESOURCE_STATE_INDEX_BUFFER;

struct Mesh {
    LocalBox bounds;
    Resource data;
    D3D12_VERTEX_BUFFER_VIEW vertices{};
    D3D12_INDEX_BUFFER_VIEW indices{};
    std::vector<uint8_t> pending;
    bool ready = false;
};
struct Texture {
    Resource data;
    UINT width = 0, height = 0, slot = 0;
    std::vector<uint8_t> pending;
    std::vector<D3D12_PLACED_SUBRESOURCE_FOOTPRINT> levels;
    bool linearData = false;
    bool filtered = false;
    bool ready = false;
};

struct Renderer {
    ComPtr<ID3D12Device> device;
    std::wstring adapter;
    Commands commands;
    // O alocador de cada sobreposição vive até a cerca do respectivo quadro.
    // Os recursos só são criados se a câmera chegar a ser desenhada.
    FrameSlot overlays[2][8]{};
    int nextLayer = 0, layerCount = 0;
    Pipeline pipeline;
    std::unordered_map<uint32_t, SurfaceProgram> programs;
    std::unordered_map<int, ComPtr<ID3D12PipelineState>> composites;
    int composite = 0;
    float strengths[4]{};
    ComPtr<ID3D12QueryHeap> timestamps;
    Resource timings[2];
    UINT64 ticksPerSecond = 0;
    bool recorded[2]{};
    double completedMs = -1;
    bool instancing = true;
    bool frustumCulling = true;
    int culled = 0;
    std::vector<SGDraw> compact;
    std::vector<int> shadowOnly;
    int colorBatches = 0, shadowBatches = 0;
    ComPtr<IDXGISwapChain3> swap;
    ComPtr<ID3D12DescriptorHeap> views, dsv, rtv;
    UINT srvSize = 0, dsvSize = 0, rtvSize = 0;
    Resource target, multisample, sceneColor, glow[2], depth, shadow, back[2], readback;
    SGVolumeWheels volume{};
    LightGrid lighting;
    LocalShadows localShadows;
    LocalShadows::Sources shadowSources{-1,-1,-1};
    Resource localAtlas;
    std::vector<SGSpriteLight> spriteSources;
    size_t spriteBytes() const { return spriteSources.size()*sizeof(SGSpriteLight); }
    UINT smallWidth = 0, smallHeight = 0;
    std::unordered_map<int, Mesh> meshes;
    std::unordered_map<int, Texture> textures;
    UINT width = 0, height = 0;
    bool rendered = false;

    ~Renderer() {
        try {
            commands.drain();
        } catch (...) {
            // Um dispositivo removido já não pode completar a cerca.
        }
    }

    D3D12_CPU_DESCRIPTOR_HANDLE srv(UINT n) {
        auto handle = views->GetCPUDescriptorHandleForHeapStart();
        handle.ptr += n * srvSize;
        return handle;
    }
    D3D12_CPU_DESCRIPTOR_HANDLE colorHandle(UINT n) {
        auto handle = rtv->GetCPUDescriptorHandleForHeapStart();
        handle.ptr += n * rtvSize;
        return handle;
    }
    D3D12_GPU_DESCRIPTOR_HANDLE gpu(UINT n) {
        auto handle = views->GetGPUDescriptorHandleForHeapStart();
        handle.ptr += n * srvSize;
        return handle;
    }
    D3D12_CPU_DESCRIPTOR_HANDLE depthHandle(UINT index) {
        auto handle = dsv->GetCPUDescriptorHandleForHeapStart();
        handle.ptr += index*dsvSize;
        return handle;
    }
    void sampleView(ID3D12Resource *texture, DXGI_FORMAT format, UINT index) {
        D3D12_SHADER_RESOURCE_VIEW_DESC desc{};
        desc.Format = format;
        desc.ViewDimension = D3D12_SRV_DIMENSION_TEXTURE2D;
        desc.Shader4ComponentMapping = D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING;
        desc.Texture2D.MipLevels = UINT_MAX;
        device->CreateShaderResourceView(texture, &desc, srv(index));
    }
    Resource makeDepth(UINT w, UINT h, UINT index) {
        const bool forShadow = index!=0;
        auto desc = textureDesc(forShadow ? DXGI_FORMAT_R32_TYPELESS : depthFormat, w, h);
        desc.Flags = D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL;
        desc.SampleDesc.Count = forShadow ? 1 : pipeline.samples;
        D3D12_CLEAR_VALUE clear{depthFormat, {}};
        clear.DepthStencil.Depth = index==2 ? 0.f : 1.f;
        auto result = resource(device.Get(), D3D12_HEAP_TYPE_DEFAULT,
                               forShadow ? sampling : D3D12_RESOURCE_STATE_DEPTH_WRITE, desc, &clear);
        D3D12_DEPTH_STENCIL_VIEW_DESC view{};
        view.Format = depthFormat;
        view.ViewDimension = desc.SampleDesc.Count > 1 ? D3D12_DSV_DIMENSION_TEXTURE2DMS
                                                       : D3D12_DSV_DIMENSION_TEXTURE2D;
        device->CreateDepthStencilView(result.Get(), &view, depthHandle(index));
        if (forShadow)
            sampleView(result.Get(), DXGI_FORMAT_R32_FLOAT, index==1 ? shadowIndex : localAtlasIndex);
        return result;
    }

    void selectAdapter(IDXGIFactory4 *factory, bool warp) {
        DXGI_ADAPTER_DESC1 desc{};
        if (!warp) {
            ComPtr<IDXGIFactory6> factory6;
            factory->QueryInterface(IID_PPV_ARGS(&factory6));
            for (UINT i = 0;; ++i) {
                ComPtr<IDXGIAdapter1> candidate;
                const auto result = factory6 ? factory6->EnumAdapterByGpuPreference(
                                                    i, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE,
                                                    IID_PPV_ARGS(&candidate))
                                             : factory->EnumAdapters1(i, &candidate);
                if (result == DXGI_ERROR_NOT_FOUND)
                    break;
                check(result, "EnumAdapters");
                check(candidate->GetDesc1(&desc), "GetDesc1");
                if (!(desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) &&
                    SUCCEEDED(D3D12CreateDevice(candidate.Get(), D3D_FEATURE_LEVEL_11_0,
                                                 IID_PPV_ARGS(&device)))) {
                    adapter = desc.Description;
                    pipeline.chooseSamples(device.Get());
                    return;
                }
            }
        }
        ComPtr<IDXGIAdapter1> software;
        check(factory->EnumWarpAdapter(IID_PPV_ARGS(&software)), "EnumWarpAdapter");
        check(D3D12CreateDevice(software.Get(), D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&device)),
              "D3D12CreateDevice (WARP)");
        check(software->GetDesc1(&desc), "GetDesc1");
        adapter = std::wstring(L"WARP - ") + desc.Description;
    }

    void initialize(HWND window, const wchar_t *shaders, bool warp) {
        RECT rect{};
        require(window && GetClientRect(window, &rect) && shaders && *shaders, "Janela ou pasta inválida.");
        ComPtr<IDXGIFactory4> factory;
        check(CreateDXGIFactory2(0, IID_PPV_ARGS(&factory)), "CreateDXGIFactory2");
        selectAdapter(factory.Get(), warp);
        pipeline.initialize(device.Get(), shaders);
        commands.initialize(device.Get());
        D3D12_QUERY_HEAP_DESC queries{D3D12_QUERY_HEAP_TYPE_TIMESTAMP, 4, 0};
        if (SUCCEEDED(commands.queue->GetTimestampFrequency(&ticksPerSecond)) && ticksPerSecond &&
            SUCCEEDED(device->CreateQueryHeap(&queries, IID_PPV_ARGS(&timestamps)))) {
            for (auto &result : timings)
                result = buffer(device.Get(), 2*sizeof(UINT64), D3D12_HEAP_TYPE_READBACK);
        }
        views = heap(device.Get(), D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV, localAtlasIndex+1);
        rtv = heap(device.Get(), D3D12_DESCRIPTOR_HEAP_TYPE_RTV, 4);
        rtvSize = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        dsv = heap(device.Get(), D3D12_DESCRIPTOR_HEAP_TYPE_DSV, 3);
        srvSize = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV);
        dsvSize = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_DSV);
        shadow = makeDepth(shadowSize, shadowSize, 1);
        DXGI_SWAP_CHAIN_DESC1 desc{};
        desc.Width = std::max(1L, rect.right);
        desc.Height = std::max(1L, rect.bottom);
        desc.Format = swapFormat;
        desc.SampleDesc.Count = 1;
        desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        desc.BufferCount = 2;
        desc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD;
        ComPtr<IDXGISwapChain1> base;
        check(factory->CreateSwapChainForHwnd(commands.queue.Get(), window, &desc, nullptr, nullptr, &base),
              "CreateSwapChainForHwnd");
        check(base.As(&swap), "IDXGISwapChain3");
        factory->MakeWindowAssociation(window, DXGI_MWA_NO_ALT_ENTER);
        resize(desc.Width, desc.Height);
        clear();
    }

    void resize(UINT w, UINT h) {
        require(w && h && w <= 16384 && h <= 16384, "Tamanho de janela inválido.");
        if (width == w && height == h && target && depth)
            return;
        commands.drain();
        rendered = false;
        nextLayer = layerCount = 0;
        target.Reset();
        sceneColor.Reset();
        for (auto &g : glow)
            g.Reset();
        multisample.Reset();
        depth.Reset();
        readback.Reset();
        if (width) {
            for (auto &r : back)
                r.Reset();
            check(swap->ResizeBuffers(2, w, h, swapFormat, 0), "ResizeBuffers");
        }
        width = w;
        height = h;
        for (UINT i = 0; i < 2; ++i)
            check(swap->GetBuffer(i, IID_PPV_ARGS(&back[i])), "GetBuffer");
        // O flip discard não garante o conteúdo após Present. Conservamos a
        // imagem em VRAM e só a transferimos para a CPU em sg_capture.
        auto desc = textureDesc(DXGI_FORMAT_B8G8R8A8_TYPELESS, w, h);
        desc.Flags = D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
        target = resource(device.Get(), D3D12_HEAP_TYPE_DEFAULT, D3D12_RESOURCE_STATE_COPY_SOURCE, desc);
        D3D12_RENDER_TARGET_VIEW_DESC view{};
        view.Format = srgb;
        view.ViewDimension = D3D12_RTV_DIMENSION_TEXTURE2D;
        device->CreateRenderTargetView(target.Get(), &view, colorHandle(1));
        desc.Format = linearFormat;
        sceneColor = resource(device.Get(), D3D12_HEAP_TYPE_DEFAULT, sampling, desc);
        sampleView(sceneColor.Get(), linearFormat, colorIndex);
        if (pipeline.samples > 1) {
            desc.SampleDesc.Count = pipeline.samples;
            multisample = resource(device.Get(), D3D12_HEAP_TYPE_DEFAULT, D3D12_RESOURCE_STATE_RENDER_TARGET,
                                   desc);
        }
        view.Format = linearFormat;
        view.ViewDimension = multisample ? D3D12_RTV_DIMENSION_TEXTURE2DMS : D3D12_RTV_DIMENSION_TEXTURE2D;
        device->CreateRenderTargetView(multisample ? multisample.Get() : sceneColor.Get(), &view,colorHandle(0));
        smallWidth=(w+3)/4;
        smallHeight=(h+3)/4;
        desc=textureDesc(linearFormat, smallWidth, smallHeight);
        desc.Flags=D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
        view.ViewDimension=D3D12_RTV_DIMENSION_TEXTURE2D;
        for (UINT i=0;i<2;++i) {
            glow[i]=resource(device.Get(),D3D12_HEAP_TYPE_DEFAULT,sampling,desc);
            device->CreateRenderTargetView(glow[i].Get(),&view,colorHandle(2+i));
            sampleView(glow[i].Get(),linearFormat,glowIndex+i);
        }
        depth = makeDepth(w, h, 0);
    }

    // A troca só acontece depois de compilar todos os passes e concluir o uso da versão anterior.
    void surface(int id, const char *source, int bytes) {
        require(id > 0 && id <= 4096 && bytes > 0, "Programa de superfície inválido.");
        SurfaceProgram next;
        next.build(device.Get(), pipeline, source, size_t(bytes));
        if (programs.contains(id))
            commands.drain();
        programs.insert_or_assign(id, std::move(next));
    }

    void screenProgram(int id, const char *source, int bytes) {
        require(id > 0 && id <= 32 && bytes > 0, "Programa de tela inválido.");
        auto pixel = compileGraph(source, size_t(bytes), "Tela.hlsl", "PSComposite");
        auto next = pipeline.create(device.Get(), Composite, pipeline.screenVertex, pixel);
        if (composites.contains(id)) commands.drain();
        composites.insert_or_assign(id, std::move(next));
    }

    void selectScreen(int id, const float *values) {
        require(!id || (values && composites.contains(id)), "Programa de tela ausente.");
        for (int i = 0; i < 4; ++i)
            require(!id || (values[i] >= 0 && values[i] <= 1), "Intensidade do passe fora da faixa.");
        composite = id;
        for (int i = 0; i < 4; ++i) strengths[i] = id ? values[i] : 0;
    }

    void reload(const wchar_t *directory) {
        require(directory && *directory, "Pasta de shaders ausente.");
        Pipeline next;
        next.samples = pipeline.samples;
        next.initialize(device.Get(), directory);
        commands.drain();
        pipeline = std::move(next);
        programs.clear();
        composites.clear();
        composite = 0;
    }

    void clear() {
        commands.drain();
        lighting.clear();
        localAtlas.Reset();
        shadowSources.fill(-1);
        spriteSources.clear();
        nextLayer = layerCount = 0;
        for (auto &set : overlays) for (auto &slot : set) slot = FrameSlot{};
        programs.clear();
        composites.clear();
        composite = 0;
        meshes.clear();
        compact.clear();
        shadowOnly.clear();
        culled=0;
        recorded[0] = recorded[1] = false;
        completedMs = -1;
        textures.clear();
        for (auto &slot : commands.slots) {
            slot.upload.Reset();
            slot.capacity = 0;
        }
        const uint8_t white[4] = {255, 255, 255, 255};
        texture(0, white, 1, 1, 4);
    }

    void mesh(int id, const SGVertex *v, int vc, const uint32_t *indices, int ic) {
        require(id > 0 && v && indices && vc > 0 && vc <= 8000000 && ic > 0 && ic <= 24000000 &&
                    ic % 3 == 0, "Malha de triângulos inválida.");
        for (int i = 0; i < ic; ++i)
            require(indices[i] < UINT(vc), "Índice fora dos limites da malha.");
        const UINT vbytes = vc * sizeof(*v), ibytes = ic * sizeof(*indices);
        auto &m = meshes[id];
        m.bounds.update(v,vc);
        if (!m.data || m.vertices.SizeInBytes + m.indices.SizeInBytes != vbytes + ibytes) {
            if (m.data)
                commands.drain();
            m.data = buffer(device.Get(), vbytes + ibytes, D3D12_HEAP_TYPE_DEFAULT);
            m.ready = false;
        }
        auto address = m.data->GetGPUVirtualAddress();
        m.vertices = {address, vbytes, sizeof(*v)};
        m.indices = {address + vbytes, ibytes, DXGI_FORMAT_R32_UINT};
        m.pending.resize(vbytes + ibytes);
        std::memcpy(m.pending.data(), v, vbytes);
        std::memcpy(m.pending.data() + vbytes, indices, ibytes);
    }

    void texture(int id, const uint8_t *pixels, UINT w, UINT h, int stride, bool linearData=false) {
        require(pixels && w && h && w <= 16384 && h <= 16384 && stride >= int(4 * w),
                "Textura BGRA inválida.");
        require(textures.contains(id) || textures.size() < shadowIndex, "Limite de texturas excedido.");
        auto [it, inserted] = textures.try_emplace(id);
        auto &t = it->second;
        if (inserted)
            t.slot = UINT(textures.size() - 1);
        if (t.width != w || t.height != h || t.linearData != linearData) {
            t.linearData = linearData;
            if (t.data)
                commands.drain();
            t.data.Reset();
            t.width = w;
            t.height = h;
            t.filtered = false;
            t.ready = false;
        }
        auto pitch = footprint(nullptr, w, h, srgb).PlacedFootprint.Footprint.RowPitch;
        t.pending.resize(size_t(pitch) * h);
        for (UINT i = 0; i < h; ++i)
            std::memcpy(t.pending.data() + size_t(i) * pitch, pixels + size_t(i) * stride, w * 4);
    }

    void prepareTexture(Texture &t) {
        // Os desenhos indicam o filtro no primeiro uso. A interface atualizada
        // a cada quadro e os sprites pixelados precisam apenas do nível zero.
        if (!t.data) {
            const auto format=t.linearData?DXGI_FORMAT_B8G8R8A8_UNORM:srgb;
            auto desc = textureDesc(format, t.width, t.height);
            if (t.filtered)
                desc.MipLevels = UINT16(std::bit_width(std::max(t.width, t.height)));
            t.levels.resize(desc.MipLevels);
            device->GetCopyableFootprints(&desc, 0, desc.MipLevels, 0, t.levels.data(),
                                          nullptr, nullptr, nullptr);
            t.data = resource(device.Get(), D3D12_HEAP_TYPE_DEFAULT, D3D12_RESOURCE_STATE_COPY_DEST, desc);
            sampleView(t.data.Get(), format, t.slot);
        }
        const auto &last = t.levels.back();
        t.pending.resize(last.Offset + size_t(last.Footprint.RowPitch) * last.Footprint.Height);
        for (size_t i = 1; i < t.levels.size(); ++i)
            downsample(t.pending.data(), t.levels[i - 1], t.levels[i],t.linearData);
    }

    size_t upload(FrameSlot &slot, const SGFrame &frame, const SGDraw *draws, int count, bool selection) {
        auto align = [](size_t offset) { return (offset + 511) & ~size_t(511); };
        lighting.prepare(frame.viewProjection,width,height);
        const size_t lights=frameBytes+size_t(count)*drawBytes;
        const size_t sprites = lights+lighting.lightBytes();
        const size_t masks = sprites+spriteBytes();
        size_t offset = masks+lighting.maskBytes();
        // b2 tem 512 bytes e alinhamento de 256. Sem atlas, aponta para a
        // própria base, sem leituras de faces e sem custo extra de upload.
        size_t faces=0;
        if(localShadows.count) {
            faces=(offset+255)&~size_t(255);
            offset=faces+sizeof(localShadows.faces);
        }
        size_t needed = offset;
        for (auto &[id, m] : meshes)
            needed += m.pending.size();
        for (auto &[id, t] : textures)
            if (!t.pending.empty())
                needed = align(needed) + t.pending.size();
        slot.reserve(device.Get(), needed);
        auto *list = commands.list.Get();
        auto *storage = slot.upload.Get();
        auto *base = mapUpload(storage);
        std::memcpy(base, &frame, sizeof(frame));
        std::memcpy(base+sizeof(frame),&volume,sizeof(volume));
        const float texel[] = {1.f/width,1.f/height,1.f/smallWidth,1.f/smallHeight};
        std::memcpy(base+sizeof(frame)+sizeof(volume),texel,sizeof(texel));
        std::memcpy(base+sizeof(frame)+sizeof(volume)+sizeof(texel),lighting.dimensions.data(),16);
        const uint32_t editor[] = {selection ? 1u : 0u, uint32_t(lighting.sources.size()),
                                   localShadows.count, LocalShadows::tile};
        std::memcpy(base+sizeof(frame)+sizeof(volume)+sizeof(texel)+16,editor,sizeof(editor));
        std::memcpy(base+sceneBytes-sizeof(strengths),strengths,sizeof(strengths));
        if(!lighting.sources.empty()){
            std::memcpy(base+lights,lighting.sources.data(),lighting.lightBytes());
            std::memcpy(base+masks,lighting.masks.data(),lighting.maskBytes());
        }
        if(!spriteSources.empty())
            std::memcpy(base+sprites,spriteSources.data(),spriteBytes());
        if(faces) std::memcpy(base+faces,localShadows.faces.data(),sizeof(LocalFace)*localShadows.count);
        for (int i = 0; i < count; ++i)
            std::memcpy(base + frameBytes + i * drawBytes, draws + i, sizeof(SGDraw));
        for (auto &[id, m] : meshes) {
            if (m.pending.empty())
                continue;
            if (m.ready)
                transition(list, m.data.Get(), meshRead, D3D12_RESOURCE_STATE_COPY_DEST);
            std::memcpy(base + offset, m.pending.data(), m.pending.size());
            list->CopyBufferRegion(m.data.Get(), 0, storage, offset, m.pending.size());
            transition(list, m.data.Get(), D3D12_RESOURCE_STATE_COPY_DEST, meshRead);
            offset += m.pending.size();
            m.ready = true;
            m.pending.clear();
        }
        for (auto &[id, t] : textures) {
            if (t.pending.empty())
                continue;
            if (t.ready)
                transition(list, t.data.Get(), sampling, D3D12_RESOURCE_STATE_COPY_DEST);
            offset = align(offset);
            std::memcpy(base + offset, t.pending.data(), t.pending.size());
            D3D12_TEXTURE_COPY_LOCATION source{};
            source.pResource = storage;
            source.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
            auto dest = plane(t.data.Get());
            for (UINT i = 0; i < t.levels.size(); ++i) {
                source.PlacedFootprint = t.levels[i];
                source.PlacedFootprint.Offset += offset;
                dest.SubresourceIndex = i;
                list->CopyTextureRegion(&dest, 0, 0, 0, &source, nullptr);
            }
            transition(list, t.data.Get(), D3D12_RESOURCE_STATE_COPY_DEST, sampling);
            offset += t.pending.size();
            t.ready = true;
            t.pending.clear();
            if (t.levels.size() > 1)
                std::vector<uint8_t>().swap(t.pending);
        }
        storage->Unmap(0, nullptr);
        return faces;
    }

    void render(const SGFrame &frame, const SGDraw *draws, int count, bool vsync,
                int layer = 0, int layers = 1, bool clearDepth = true) {
        require(layers >= 1 && layers <= 9 && layer >= 0 && layer < layers, "Índice de câmera inválido.");
        require(layer == 0 || (nextLayer == layer && layerCount == layers), "Pilha de câmeras fora de ordem.");
        const bool last = layer + 1 == layers;
        if (layer == 0) {
            layerCount = layers;
            nextLayer = 0;
        }
        require(count >= 0 && count <= 1000000 && (!count || draws), "Lista de desenho inválida.");
        constexpr uint32_t faceMask = SG_CullBack | SG_CullFront;
        bool hasCaster=false, hasReceiver=false;
        constexpr uint32_t skipLocal=SG_NoReceive|SG_Unlit|SG_Particles|SG_Overlay|SG_Backdrop|SG_ShadowsOnly|
            SG_Wireframe|SG_DebugAlbedo|SG_DebugNormals|SG_DebugUV|SG_DebugDepth|SG_DebugRoughness|SG_DebugMetal;
        for (int i = 0; i < count; ++i) {
            const auto flags=draws[i].flags;
            hasCaster |= (flags & SG_CastShadow)!=0;
            hasReceiver |= !(flags & skipLocal);
            require(meshes.contains(draws[i].mesh), "Malha ausente.");
            require((draws[i].flags & faceMask) != faceMask, "Escolha uma única face para descartar.");
            require(!draws[i].program || programs.contains(draws[i].program), "Programa de material ausente.");
            if (draws[i].flags & SG_SpriteLit) {
                const float first=draws[i].surface[2], size=draws[i].surface[3];
                require((draws[i].flags & SG_Unlit) && !(draws[i].flags & (SG_Particles|SG_Overlay))
                        && first>=0 && size>=1 && size<=8 && first+size<=float(spriteSources.size())
                        && first==std::floor(first) && size==std::floor(size), "Faixa de luzes de sprite inválida.");
            }
            auto it = textures.find(draws[i].texture);
            require(it != textures.end(), "Textura ausente.");
            if (!(draws[i].flags & (SG_Overlay | SG_Point)))
                it->second.filtered = true;
            if (draws[i].flags & SG_DetailMaps) {
                require(!(draws[i].flags & (SG_Particles|SG_Overlay)), "Tipo de desenho sem suporte a mapas.");
                for (UINT j=0;j<4;++j) {
                    float id=draws[i].velocityGravity[j];
                    if (!id) continue;
                    require(id>=1 && id<16777216 && float(int(id))==id, "Identificador de mapa inválido.");
                    auto found=textures.find(int(id));
                    require(found!=textures.end() && found->second.linearData==(j!=3), "Mapa ausente ou espaço de cor incorreto.");
                    found->second.filtered=true;
                }
            }
        }
        // As instâncias visíveis permanecem contíguas na ordem do autor. Uma peça
        // fora da câmera ainda pode fazer sombra em outra que esteja no quadro.
        // W guarda a luz transmitida em 0..1 (Soft) ou em 2..3 (Hard).
        const float sunW=frame.sunDirection[3];
        const bool shadows = frame.shadow[3] > 0 && frame.sunPower[3] > 0 &&
                             (sunW < 1 || (sunW >= 2 && sunW < 3));
        const ViewFrustum frustum(frame.viewProjection);
        const auto selectedSources=localShadows.prepare(lighting,frame,frustum,hasCaster && hasReceiver);
        if(localShadows.count && !localAtlas)
            localAtlas=makeDepth(LocalShadows::width,LocalShadows::height,2);
        int sceneDraws=count;
        while(sceneDraws>0 && (draws[sceneDraws-1].flags & (SG_Overlay | SG_Backdrop))==SG_Overlay)
            --sceneDraws;
        require(last || sceneDraws == count, "A interface deve ser enviada na última câmera.");
        int colorDraws=sceneDraws;
        culled=0;
        if(frustumCulling && sceneDraws>0){
            compact.clear();
            shadowOnly.clear();
            for(int i=0;i<sceneDraws;++i){
                const auto& item=draws[i];
                if(frustum.outside(meshes.at(item.mesh).bounds,item)){
                    if(!culled){
                        compact.reserve(count);
                        compact.insert(compact.end(),draws,draws+i);
                    }
                    ++culled;
                    if((shadows || localShadows.count) && (item.flags & SG_CastShadow)) shadowOnly.push_back(i);
                }else if(culled)compact.push_back(item);
            }
            if(culled){
                colorDraws=int(compact.size());
                for(int i:shadowOnly)compact.push_back(draws[i]);
                compact.insert(compact.end(),draws+sceneDraws,draws+count);
                sceneDraws=colorDraws+int(shadowOnly.size());
                draws=compact.data();
                count=int(compact.size());
            }
        }
        for (auto &[id, t] : textures)
            if (!t.pending.empty())
                prepareTexture(t);
        const auto index = swap->GetCurrentBackBufferIndex();
        auto &slot = layer ? overlays[index][layer-1] : commands.slots[index];
        if (!slot.allocator)
            check(device->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, IID_PPV_ARGS(&slot.allocator)),
                  "Create camera allocator");
        commands.begin(slot);
        auto *list = commands.list.Get();
        if (timestamps && layer == 0) {
            // begin já esperou a cerca deste slot. Não introduz uma espera no quadro atual.
            if (recorded[index]) {
                D3D12_RANGE dataRange{0, 2*sizeof(UINT64)}, readOnly{};
                void *data = nullptr;
                check(timings[index]->Map(0, &dataRange, &data), "Map GPU timestamps");
                const auto *values = static_cast<const UINT64 *>(data);
                if (values[1] >= values[0])
                    completedMs = double(values[1]-values[0])*1000.0/double(ticksPerSecond);
                timings[index]->Unmap(0, &readOnly);
            }
            list->EndQuery(timestamps.Get(), D3D12_QUERY_TYPE_TIMESTAMP, index*2);
        }
        bool selection = false;
        for (int i = 0; i < colorDraws && !selection; ++i)
            selection = (draws[i].flags & SG_Selected) != 0;
        const size_t faceOffset=upload(slot, frame, draws, count, selection);
        list->SetGraphicsRootSignature(pipeline.root.Get());
        ID3D12DescriptorHeap *heaps[] = {views.Get()};
        list->SetDescriptorHeaps(1, heaps);
        list->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        const auto constants = slot.upload->GetGPUVirtualAddress();
        list->SetGraphicsRootConstantBufferView(0, constants);
        auto lightsAddress=lighting.sources.empty() && spriteSources.empty()
            ? constants : constants+frameBytes+UINT64(count)*drawBytes;
        list->SetGraphicsRootShaderResourceView(9,lightsAddress);
        list->SetGraphicsRootShaderResourceView(10,lighting.sources.empty() ? constants
            : lightsAddress+lighting.lightBytes()+spriteBytes());
        list->SetGraphicsRootConstantBufferView(12,constants+faceOffset);
        list->SetGraphicsRoot32BitConstant(13,0,0);
        list->SetGraphicsRootDescriptorTable(11,gpu(0));
        list->SetGraphicsRootDescriptorTable(4,gpu(0));
        UINT detailSlots[4]{};
        for(UINT j=0;j<4;++j) list->SetGraphicsRootDescriptorTable(5+j,gpu(0));
        // Apenas os overlays finais compõem o HUD em sRGB. O céu faz parte da cena HDR.
        colorBatches = shadowBatches = 0;
        Pass active = PassCount;
        uint32_t lastProgram = 0, lastCull = 0;
        auto bind = [&](Pass pass, const SGDraw &draw) {
            const uint32_t program = pass <= BlendDepth ? draw.program : 0;
            const bool doubleShadow=(pass==Shadow || pass==LocalShadow) && (draw.flags & SG_TwoSidedShadow);
            const uint32_t cull = doubleShadow ? 0u : draw.flags & faceMask;
            if (active == pass && lastProgram == program && lastCull == cull) return;
            auto &states = program ? programs.at(program).stages[pass]
                : localShadows.count && pass<=Add ? pipeline.projected[pass] : pipeline.states[pass];
            list->SetPipelineState(pipeline.raster(device.Get(), pass, states, cull));
            active = pass;
            lastProgram = program;
            lastCull = cull;
        };
        auto submit = [&](int first,int instances) {
            const auto &draw=draws[first];
            const auto &m=meshes.at(draw.mesh);
            const auto base=constants + frameBytes + UINT64(first)*drawBytes;
            D3D12_VERTEX_BUFFER_VIEW buffers[]={m.vertices,{base,UINT(instances)*drawBytes,drawBytes}};
            list->IASetVertexBuffers(0,2,buffers);
            list->IASetIndexBuffer(&m.indices);
            list->SetGraphicsRootConstantBufferView(1,base);
            list->SetGraphicsRootDescriptorTable(2,gpu(textures.at(draw.texture).slot));
            if (active!=LocalShadow && (draw.flags & SG_DetailMaps)) {
                for(UINT j=0;j<4;++j) {
                    UINT slot=textures.at(int(draw.velocityGravity[j])).slot;
                    if (detailSlots[j]!=slot) {
                        detailSlots[j]=slot;
                        list->SetGraphicsRootDescriptorTable(5+j,gpu(slot));
                    }
                }
            }
            list->DrawIndexedInstanced(m.indices.SizeInBytes/4,UINT(instances),0,0,0);
        };
        // O mesmo caminho de materiais, recorte de alfa, faces e instâncias
        // serve ao sol e ao atlas. Cada projeção local tem seu próprio frustum.
        auto drawScene=[&](bool caster,const ViewFrustum *face) {
            const int stageCount=caster?sceneDraws:colorDraws;
            for (int i=0; i<stageCount; ++i) {
                const auto &draw=draws[i];
                // A peça invisível ainda participa da máscara do editor. Nunca
                // enviar sua geometria ao passe de cor, nem com material próprio.
                if(caster ? !(draw.flags & SG_CastShadow) : (draw.flags & SG_ShadowsOnly)) continue;
                const LocalBox *box=face ? &meshes.at(draw.mesh).bounds : nullptr;
                if(face && face->outside(*box,draw)) continue;
                bind(face ? LocalShadow : caster ? Shadow : passOf(draw.flags), draw);
                int instances=1;
                if(instancing && !(draw.flags & (SG_Alpha|SG_Additive|SG_Particles|SG_Overlay|SG_Backdrop|SG_Wireframe))) {
                    while(i+instances<stageCount) {
                        const auto &next=draws[i+instances];
                        if(face ? (!compatibleLocalCaster(draw,next) || face->outside(*box,next))
                                : !compatible(draw,next)) break;
                        ++instances;
                    }
                }
                submit(i,instances);
                i+=instances-1;
                if(caster)++shadowBatches;
                else ++colorBatches;
            }
        };
        if(localShadows.count) {
            constexpr UINT tile=LocalShadows::tile, cols=LocalShadows::columns;
            const auto depthView=depthHandle(2);
            transition(list,localAtlas.Get(),sampling,D3D12_RESOURCE_STATE_DEPTH_WRITE);
            list->OMSetRenderTargets(0,nullptr,FALSE,&depthView);
            list->SetGraphicsRootDescriptorTable(3,gpu(0));
            const D3D12_RECT area{0,0,LONG(tile*std::min(cols,localShadows.count)),
                                 LONG(tile*((localShadows.count+cols-1)/cols))};
            list->ClearDepthStencilView(depthView,D3D12_CLEAR_FLAG_DEPTH,0,0,1,&area);
            for(UINT i=0;i<localShadows.count;++i) {
                const LONG x=LONG(i%cols*tile), y=LONG(i/cols*tile);
                const D3D12_VIEWPORT port{float(x),float(y),float(tile),float(tile),0,1};
                const D3D12_RECT rect{x,y,x+LONG(tile),y+LONG(tile)};
                list->RSSetViewports(1,&port);
                list->RSSetScissorRects(1,&rect);
                list->SetGraphicsRoot32BitConstant(13,i+1,0);
                const auto frustum=localShadows.faces[i].frustum();
                drawScene(true,&frustum);
            }
            list->SetGraphicsRoot32BitConstant(13,0,0);
            transition(list,localAtlas.Get(),D3D12_RESOURCE_STATE_DEPTH_WRITE,sampling);
            list->SetGraphicsRootDescriptorTable(11,gpu(localAtlasIndex));
        }
        for (int stage = shadows ? 0 : 1; stage < 2; ++stage) {
            const bool caster = stage == 0;
            const UINT w = caster ? shadowSize : width, h = caster ? shadowSize : height;
            const D3D12_VIEWPORT viewport{0, 0, float(w), float(h), 0, 1};
            const D3D12_RECT rect{0, 0, LONG(w), LONG(h)};
            list->RSSetViewports(1, &viewport);
            list->RSSetScissorRects(1, &rect);
            const auto depthView = depthHandle(caster);
            if (caster) {
                transition(list, shadow.Get(), sampling, D3D12_RESOURCE_STATE_DEPTH_WRITE);
                list->OMSetRenderTargets(0, nullptr, FALSE, &depthView);
                list->SetGraphicsRootDescriptorTable(3, gpu(0));
            } else {
                if (!multisample)
                    transition(list, sceneColor.Get(), sampling,
                               D3D12_RESOURCE_STATE_RENDER_TARGET);
                auto colorView = colorHandle(0);
                list->OMSetRenderTargets(1, &colorView, FALSE, &depthView);
                const auto *bg = frame.backgroundFog;
                const float clearColor[] = {bg[0], bg[1], bg[2], 1};
                if (layer == 0) list->ClearRenderTargetView(colorView, clearColor, 0, nullptr);
                list->SetGraphicsRootDescriptorTable(3, gpu(shadowIndex));
            }
            if (caster || layer == 0 || clearDepth)
                list->ClearDepthStencilView(depthView, D3D12_CLEAR_FLAG_DEPTH, 1, 0, 0, nullptr);
            drawScene(caster,nullptr);
            // A máscara usa apenas o alfa do alvo linear após as transparências.
            // Reutilizamos a profundidade da cena, sem tingir os materiais.
            if (!caster && selection) {
                for (int i = 0; i < colorDraws; ++i) {
                    const auto &draw = draws[i];
                    if (!(draw.flags & SG_Selected) || (draw.flags & (SG_Overlay | SG_Particles)))
                        continue;
                    bind(Selection, draw);
                    int instances = 1;
                    if (instancing)
                        while (i+instances < colorDraws && compatible(draw,draws[i+instances]))
                            ++instances;
                    submit(i,instances);
                    i += instances-1;
                    ++colorBatches;
                }
            }
            if (caster)
                transition(list, shadow.Get(), D3D12_RESOURCE_STATE_DEPTH_WRITE, sampling);
        }
        if (!last) {
            // A mesma fila garante a ordem sem bloquear a CPU entre as câmeras.
            // Com MSAA a cor permanece no alvo multiamostrado até a última.
            if (!multisample)
                transition(list, sceneColor.Get(), D3D12_RESOURCE_STATE_RENDER_TARGET, sampling);
            commands.submit(slot);
            shadowSources=selectedSources;
            nextLayer = layer + 1;
            rendered = false;
            return;
        }
        auto *front = back[index].Get();
        if (multisample) {
            transition(list, multisample.Get(), D3D12_RESOURCE_STATE_RENDER_TARGET,
                       D3D12_RESOURCE_STATE_RESOLVE_SOURCE);
            transition(list, sceneColor.Get(), sampling, D3D12_RESOURCE_STATE_RESOLVE_DEST);
            list->ResolveSubresource(sceneColor.Get(), 0, multisample.Get(), 0, linearFormat);
            transition(list, multisample.Get(), D3D12_RESOURCE_STATE_RESOLVE_SOURCE,
                       D3D12_RESOURCE_STATE_RENDER_TARGET);
            transition(list, sceneColor.Get(), D3D12_RESOURCE_STATE_RESOLVE_DEST, sampling);
        } else {
            transition(list, sceneColor.Get(), D3D12_RESOURCE_STATE_RENDER_TARGET, sampling);
        }
        auto screen = [&](Pass pass, UINT output, UINT source, UINT w, UINT h) {
            D3D12_VIEWPORT view{0,0,float(w),float(h),0,1};
            D3D12_RECT rect{0,0,LONG(w),LONG(h)};
            list->RSSetViewports(1,&view);
            list->RSSetScissorRects(1,&rect);
            auto surface=colorHandle(output);
            list->OMSetRenderTargets(1,&surface,FALSE,nullptr);
            list->SetGraphicsRootDescriptorTable(2,gpu(source));
            list->SetPipelineState(pass == Composite && composite ? composites.at(composite).Get() : pipeline.states[pass].both.Get());
            list->DrawInstanced(3,1,0,0);
        };
        if (volume.optics.grade.base.settings.glare[3]>0 && volume.optics.grade.base.settings.glare[0]>0) {
            auto blur=[&](Pass pass,UINT dest,UINT source) {
                transition(list,glow[dest].Get(),sampling,D3D12_RESOURCE_STATE_RENDER_TARGET);
                screen(pass,2+dest,source,smallWidth,smallHeight);
                transition(list,glow[dest].Get(),D3D12_RESOURCE_STATE_RENDER_TARGET,sampling);
            };
            blur(Extract,0,colorIndex);
            blur(BlurX,1,glowIndex);
            blur(BlurY,0,glowIndex+1);
            list->SetGraphicsRootDescriptorTable(4,gpu(glowIndex));
        }
        transition(list,target.Get(),D3D12_RESOURCE_STATE_COPY_SOURCE,D3D12_RESOURCE_STATE_RENDER_TARGET);
        screen(Composite,1,colorIndex,width,height);
        if (sceneDraws<count) {
            for(int i=sceneDraws;i<count;++i) {
                if(draws[i].flags & SG_ShadowsOnly) continue;
                bind(Hud, draws[i]);
                submit(i,1);
                ++colorBatches;
            }
        }
        transition(list,target.Get(),D3D12_RESOURCE_STATE_RENDER_TARGET,D3D12_RESOURCE_STATE_COPY_SOURCE);
        transition(list, front, D3D12_RESOURCE_STATE_PRESENT, D3D12_RESOURCE_STATE_COPY_DEST);
        list->CopyResource(front, target.Get());
        transition(list, front, D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_PRESENT);
        if (timestamps) {
            list->EndQuery(timestamps.Get(), D3D12_QUERY_TYPE_TIMESTAMP, index*2+1);
            list->ResolveQueryData(timestamps.Get(), D3D12_QUERY_TYPE_TIMESTAMP, index*2, 2,
                                   timings[index].Get(), 0);
            recorded[index] = true;
        }
        commands.submit(slot);
        // Os timestamps e o buffer de leitura do quadro pertencem à base.
        if (layer) commands.slots[index].fenceValue = slot.fenceValue;
        nextLayer = layerCount = 0;
        check(swap->Present(vsync ? 1 : 0, 0), "Present");
        shadowSources=selectedSources;
        rendered = true;
    }

    void capture(uint8_t *pixels, UINT w, UINT h, int stride) {
        require(rendered && pixels && w == width && h == height && stride >= int(w * 4),
                "Nenhum quadro disponível nesse tamanho.");
        auto dest = footprint(nullptr, w, h, swapFormat);
        auto pitch = dest.PlacedFootprint.Footprint.RowPitch;
        auto bytes = size_t(pitch) * h;
        if (!readback)
            readback = buffer(device.Get(), bytes, D3D12_HEAP_TYPE_READBACK);
        auto &slot = commands.slots[swap->GetCurrentBackBufferIndex()];
        commands.begin(slot);
        dest.pResource = readback.Get();
        auto source = plane(target.Get());
        commands.list->CopyTextureRegion(&dest, 0, 0, 0, &source, nullptr);
        commands.submit(slot);
        commands.wait(slot.fenceValue);
        D3D12_RANGE read{0, bytes};
        void *mapped = nullptr;
        check(readback->Map(0, &read, &mapped), "Map readback");
        for (UINT i = 0; i < h; ++i)
            std::memcpy(pixels + size_t(i) * stride, static_cast<uint8_t *>(mapped) + size_t(i) * pitch, w * 4);
        D3D12_RANGE noWrites{};
        readback->Unmap(0, &noWrites);
    }
};

thread_local wchar_t lastError[4096]{};
template<class Fn> int guarded(Fn fn) noexcept {
    lastError[0] = 0;
    try {
        fn();
        return 1;
    } catch (const std::exception &exception) {
        const auto *text = exception.what();
        auto length = std::min<size_t>(std::strlen(text), 4095);
        auto end = MultiByteToWideChar(CP_UTF8, 0, text, int(length), lastError, 4095);
        lastError[end] = 0;
    } catch (...) {
        std::wcscpy(lastError, L"Falha no renderizador Direct3D 12.");
    }
    return 0;
}
Renderer &get(void *context) {
    require(context, "Contexto gráfico ausente.");
    return *static_cast<Renderer *>(context);
}
} // namespace somnium::graphics

using namespace somnium::graphics;
SG_API void *sg_create(void *hwnd, const wchar_t *shaderDirectory, int forceWarp) {
    std::unique_ptr<Renderer> renderer;
    if (!guarded([&] {
        renderer = std::make_unique<Renderer>();
        renderer->initialize(static_cast<HWND>(hwnd), shaderDirectory, forceWarp != 0);
    }))
        return nullptr;
    return renderer.release();
}
SG_API void sg_destroy(void *context) { delete static_cast<Renderer *>(context); }
SG_API const wchar_t *sg_error() { return lastError; }
SG_API const wchar_t *sg_adapter(void *context) { return context ? get(context).adapter.c_str() : L""; }
SG_API double sg_gpu_milliseconds(void *context) { return context ? get(context).completedMs : -1; }
SG_API int sg_instancing(void *context,int enabled) {
    return guarded([&]{get(context).instancing=enabled!=0;});
}
SG_API int sg_batches(void *context,int shadows) {
    return !context ? -1 : shadows ? get(context).shadowBatches : get(context).colorBatches;
}
SG_API int sg_frustum(void *context,int enabled) {
    return guarded([&]{get(context).frustumCulling=enabled!=0;});
}
SG_API int sg_culled(void *context) {
    return context ? get(context).culled : -1;
}
SG_API int sg_volume(void *context,const SGVolume *settings) {
    SGVolumeFull full{};
    if (settings) full.settings=*settings;
    return sg_volume_full(context,&full);
}
SG_API int sg_volume_full(void *context,const SGVolumeFull *settings) {
    SGVolumeGrade grade{};
    if (settings) grade.base = *settings;
    return sg_volume_grade(context, &grade);
}
SG_API int sg_volume_grade(void *context,const SGVolumeGrade *settings) {
    SGVolumeOptics optics{};
    if (settings) optics.grade = *settings;
    return sg_volume_optics(context, &optics);
}
SG_API int sg_volume_optics(void *context,const SGVolumeOptics *settings) {
    SGVolumeWheels wheels{};
    if(settings) wheels.optics=*settings;
    wheels.optics.grainSettings[1]=wheels.optics.grainSettings[2]=0; // reservados na ABI anterior
    return sg_volume_wheels(context,&wheels);
}
SG_API int sg_volume_wheels(void *context,const SGVolumeWheels *settings) {
    return guarded([&] { get(context).volume=settings ? *settings : SGVolumeWheels{}; });
}
SG_API int sg_resize(void *context, int w, int h) {
    return guarded([&] { get(context).resize(w, h); });
}
SG_API int sg_mesh(void *context, int id, const SGVertex *v, int vc, const uint32_t *indices, int ic) {
    return guarded([&] { get(context).mesh(id, v, vc, indices, ic); });
}
SG_API int sg_texture(void *context, int id, const uint8_t *pixels, int w, int h, int stride) {
    return guarded([&] {
        require(id > 0, "ID de textura inválido.");
        get(context).texture(id, pixels, w, h, stride);
    });
}
SG_API int sg_texture_data(void *context, int id, const uint8_t *pixels, int w, int h, int stride) {
    return guarded([&] {
        require(id > 0, "ID de mapa inválido.");
        get(context).texture(id, pixels, w, h, stride, true);
    });
}
SG_API int sg_clear(void *context) { return guarded([&] { get(context).clear(); }); }
SG_API int sg_lights(void *context,const SGLocalLight *sources,int count) {
    return guarded([&] {
        require(count>=0 && count<=int(LightGrid::limit) && (!count||sources),"Lista de luzes inválida.");
        for(int i=0;i<count;++i){
            for(const auto *v:{sources[i].positionRange,sources[i].colorPower,sources[i].directionCutoff,sources[i].cone})
                for(int c=0;c<4;c++)require(std::isfinite(v[c]),"Componente de luz inválido.");
        }
        auto &grid=get(context).lighting;
        if(count)grid.sources.assign(sources,sources+count);
        else grid.clear();
    });
}
SG_API int sg_sprite_lights(void *context,const SGSpriteLight *sources,int count) {
    return guarded([&] {
        require(count>=0 && count<=8*1000000 && (!count || sources),"Lista de luzes de sprite inválida.");
        for(int i=0;i<count;++i) {
            const auto &s=sources[i];
            for(const auto *v:{s.centerRadii,s.colorExponent,s.directionAngles,s.ambient})
                for(int c=0;c<4;++c) require(std::isfinite(v[c]),"Componente de luz de sprite inválido.");
            require(s.centerRadii[2]>=0 && s.centerRadii[3]>=s.centerRadii[2] && s.centerRadii[3]>0
                && s.colorExponent[3]>0 && s.directionAngles[2]>=0 && s.directionAngles[3]>=s.directionAngles[2],
                "Raio, expoente ou abertura da luz de sprite inválidos.");
        }
        auto &target=get(context).spriteSources;
        if(count) target.assign(sources,sources+count);
        else target.clear();
    });
}
SG_API int sg_light_cells(void *context){
    return context?int(static_cast<Renderer *>(context)->lighting.occupied):0;
}
SG_API int sg_shadow_source(void *context, int slot) {
    if(!context || slot<0 || slot>=3) return -1;
    return get(context).shadowSources[slot];
}
SG_API int sg_screen_program(void *context, int id, const char *source, int bytes) {
    return guarded([&] { get(context).screenProgram(id, source, bytes); });
}
SG_API int sg_screen_passes(void *context, int id, const float *values) {
    return guarded([&] { get(context).selectScreen(id, values); });
}
SG_API int sg_surface(void *context, int id, const char *source, int bytes) {
    return guarded([&] { get(context).surface(id, source, bytes); });
}
SG_API int sg_reload(void *context, const wchar_t *directory) {
    return guarded([&] { get(context).reload(directory); });
}
SG_API int sg_render_camera(void *context, const SGFrame *frame, const SGDraw *draws, int count,
                            int layer, int layers, int clearDepth, int vsync) {
    return guarded([&] {
        require(frame, "Quadro ausente.");
        get(context).render(*frame, draws, count, vsync != 0, layer, layers, clearDepth != 0);
    });
}
SG_API int sg_render(void *context, const SGFrame *frame, const SGDraw *draws, int count, int vsync) {
    return guarded([&] {
        require(frame, "Quadro ausente.");
        get(context).render(*frame, draws, count, vsync != 0);
    });
}
SG_API int sg_capture(void *context, uint8_t *pixels, int width, int height, int stride) {
    return guarded([&] { get(context).capture(pixels, width, height, stride); });
}
