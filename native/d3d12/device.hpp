// SPDX-License-Identifier: MIT
#pragma once

#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d12.h>
#include <dxgi1_6.h>
#include <d3dcompiler.h>
#include <wrl/client.h>
#include <algorithm>
#include <array>
#include <cstdint>
#include <cstring>
#include <cstdio>
#include <memory>
#include <stdexcept>
#include <string>
#include <vector>

namespace somnium::graphics {
using Microsoft::WRL::ComPtr;
using Resource = ComPtr<ID3D12Resource>;

inline void check(HRESULT result, const char *operation) {
    if (FAILED(result)) {
        char error[32];
        std::snprintf(error, sizeof(error), " (HRESULT 0x%08lX)", static_cast<unsigned long>(result));
        throw std::runtime_error(std::string(operation) + error);
    }
}

inline void require(bool condition, const char *message) {
    if (!condition)
        throw std::runtime_error(message);
}

inline ComPtr<ID3DBlob> compile(const std::wstring &path, const char *entry, const char *profile) {
    ComPtr<ID3DBlob> code, diagnostics;
    const auto status = D3DCompileFromFile(path.c_str(), nullptr, nullptr, entry, profile,
                                           D3DCOMPILE_ENABLE_STRICTNESS | D3DCOMPILE_OPTIMIZATION_LEVEL3,
                                           0, &code, &diagnostics);
    if (FAILED(status) && diagnostics)
        throw std::runtime_error(std::string(entry) + " · " +
                                 static_cast<const char *>(diagnostics->GetBufferPointer()));
    check(status, entry);
    return code;
}

inline ComPtr<ID3D12DescriptorHeap> heap(ID3D12Device *device, D3D12_DESCRIPTOR_HEAP_TYPE type,
                                         UINT count) {
    D3D12_DESCRIPTOR_HEAP_DESC desc{};
    desc.NumDescriptors = count;
    desc.Type = type;
    if (type == D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV)
        desc.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE;
    ComPtr<ID3D12DescriptorHeap> result;
    check(device->CreateDescriptorHeap(&desc, IID_PPV_ARGS(&result)), "CreateDescriptorHeap");
    return result;
}

inline Resource resource(ID3D12Device *device, D3D12_HEAP_TYPE type, D3D12_RESOURCE_STATES state,
                         const D3D12_RESOURCE_DESC &desc, const D3D12_CLEAR_VALUE *clear = nullptr) {
    D3D12_HEAP_PROPERTIES props{};
    props.Type = type;
    props.CreationNodeMask = props.VisibleNodeMask = 1;
    Resource result;
    check(device->CreateCommittedResource(&props, D3D12_HEAP_FLAG_NONE, &desc, state, clear,
                                           IID_PPV_ARGS(&result)), "CreateCommittedResource");
    return result;
}

inline Resource buffer(ID3D12Device *device, UINT64 size, D3D12_HEAP_TYPE type = D3D12_HEAP_TYPE_UPLOAD) {
    D3D12_RESOURCE_DESC desc{};
    desc.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
    desc.Width = size;
    desc.Height = desc.DepthOrArraySize = desc.MipLevels = desc.SampleDesc.Count = 1;
    desc.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
    auto state = type == D3D12_HEAP_TYPE_UPLOAD ? D3D12_RESOURCE_STATE_GENERIC_READ
                                               : D3D12_RESOURCE_STATE_COPY_DEST;
    return resource(device, type, state, desc);
}

inline D3D12_RESOURCE_DESC textureDesc(DXGI_FORMAT format, UINT w, UINT h) {
    D3D12_RESOURCE_DESC desc{};
    desc.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
    desc.Width = w;
    desc.Height = h;
    desc.DepthOrArraySize = desc.MipLevels = desc.SampleDesc.Count = 1;
    desc.Format = format;
    return desc;
}

inline void transition(ID3D12GraphicsCommandList *list, ID3D12Resource *object,
                       D3D12_RESOURCE_STATES before, D3D12_RESOURCE_STATES after) {
    D3D12_RESOURCE_BARRIER barrier{};
    barrier.Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION;
    barrier.Transition = {object, D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES, before, after};
    list->ResourceBarrier(1, &barrier);
}

inline D3D12_TEXTURE_COPY_LOCATION plane(ID3D12Resource *texture) {
    D3D12_TEXTURE_COPY_LOCATION location{};
    location.pResource = texture;
    location.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
    return location;
}

inline D3D12_TEXTURE_COPY_LOCATION footprint(ID3D12Resource *storage, UINT w, UINT h, DXGI_FORMAT format) {
    constexpr UINT alignment = D3D12_TEXTURE_DATA_PITCH_ALIGNMENT;
    const UINT pitch = (4 * w + alignment - 1) & ~(alignment - 1);
    D3D12_TEXTURE_COPY_LOCATION location{};
    location.pResource = storage;
    location.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
    location.PlacedFootprint.Footprint = {format, w, h, 1, pitch};
    return location;
}

inline uint8_t *mapUpload(ID3D12Resource *object) {
    const D3D12_RANGE noRead{0, 0};
    void *mapped = nullptr;
    check(object->Map(0, &noRead, &mapped), "Map upload");
    return static_cast<uint8_t *>(mapped);
}
} // namespace somnium::graphics
