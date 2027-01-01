// SPDX-License-Identifier: MIT
#pragma once
#include "device.hpp"

namespace somnium::graphics {
// Dois quadros em voo. Só reutilizamos o alocador e os uploads depois da cerca.
struct FrameSlot {
    ComPtr<ID3D12CommandAllocator> allocator;
    Resource upload;
    size_t capacity = 0;
    uint64_t fenceValue = 0;

    void reserve(ID3D12Device *device, size_t size) {
        if (capacity >= size)
            return;
        size = (size + 65535) & ~size_t(65535);
        upload = buffer(device, size);
        capacity = size;
    }
};

struct Commands {
    ComPtr<ID3D12CommandQueue> queue;
    ComPtr<ID3D12Fence> fence;
    ComPtr<ID3D12GraphicsCommandList> list;
    FrameSlot slots[2];
    uint64_t clock = 0;
    HANDLE event = nullptr;

    ~Commands() {
        if (event)
            CloseHandle(event);
    }

    void initialize(ID3D12Device *device) {
        D3D12_COMMAND_QUEUE_DESC d{};
        d.Type = D3D12_COMMAND_LIST_TYPE_DIRECT;
        check(device->CreateCommandQueue(&d, IID_PPV_ARGS(&queue)), "CreateCommandQueue");
        check(device->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&fence)), "CreateFence");
        event = CreateEventW(nullptr, FALSE, FALSE, nullptr);
        require(event, "CreateEventW");
        for (auto &slot : slots)
            check(device->CreateCommandAllocator(d.Type, IID_PPV_ARGS(&slot.allocator)),
                  "CreateCommandAllocator");
        check(device->CreateCommandList(0, d.Type, slots[0].allocator.Get(), nullptr, IID_PPV_ARGS(&list)),
              "CreateCommandList");
        check(list->Close(), "Close");
    }

    void wait(uint64_t value) {
        if (!value)
            return;
        const uint64_t complete = fence->GetCompletedValue();
        require(complete != UINT64_MAX, "O dispositivo Direct3D 12 foi removido.");
        if (complete < value) {
            check(fence->SetEventOnCompletion(value, event), "SetEventOnCompletion");
            require(WaitForSingleObject(event, 15000) == WAIT_OBJECT_0, "Tempo de resposta da GPU excedido.");
            require(fence->GetCompletedValue() != UINT64_MAX, "O dispositivo Direct3D 12 foi removido.");
        }
    }

    void drain() {
        if (queue && fence && event) {
            check(queue->Signal(fence.Get(), ++clock), "Signal");
            wait(clock);
        }
    }

    void begin(FrameSlot &slot) {
        wait(slot.fenceValue);
        check(slot.allocator->Reset(), "Reset command allocator");
        check(list->Reset(slot.allocator.Get(), nullptr), "Reset command list");
    }

    void submit(FrameSlot &slot) {
        check(list->Close(), "Close");
        ID3D12CommandList *lists[] = {list.Get()};
        queue->ExecuteCommandLists(1, lists);
        check(queue->Signal(fence.Get(), ++clock), "Signal");
        slot.fenceValue = clock;
    }
};
} // namespace somnium::graphics
