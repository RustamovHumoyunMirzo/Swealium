/*
 * swealium_render_surface.h - C API for Swealium's RenderSurface widget.
 *
 * Swealium is a .NET library; native code does not link against it. Instead the .NET side hands native code two values:
 *
 *     const sw_render_surface_api* api = (const sw_render_surface_api*)RenderSurface.NativeApi;   // process-wide table
 *     sw_render_surface surface        = (sw_render_surface)renderSurface.NativeHandle;           // one per widget
 *
 * and native code calls through the table. Every function is thread-safe unless noted, never throws, and returns an
 * sw_result (negative on failure). A stale or unknown handle returns SW_RESULT_INVALID_HANDLE instead of crashing.
 *
 * Modes (RenderSurface.Mode):
 *   RenderTexture  Register a render callback; it is called on the UI thread with a frame whose OpenGL framebuffer
 *                  (bound, viewport set) or CPU pixels are the target.
 *   SharedTexture  Hand Swealium a GPU texture you own with set_shared_texture; it is sampled without copying.
 *   GpuTransfer    Lock a CPU pixel buffer from any thread, write it, unlock with the changed area; Swealium uploads
 *   CpuPixels      only that area to the GPU (GpuTransfer) or shows the memory directly (CpuPixels).
 *
 * Layout matches the C# structs NativeRenderFrame, GpuTextureDescriptor and PixelRect. Copyright the Swealium authors,
 * Apache-2.0.
 */
#ifndef SWEALIUM_RENDER_SURFACE_H
#define SWEALIUM_RENDER_SURFACE_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32) && !defined(_WIN64)
#define SW_CALL __cdecl
#else
#define SW_CALL
#endif

#define SW_RENDER_SURFACE_API_VERSION 1

typedef intptr_t sw_render_surface; /* Opaque handle from RenderSurface.NativeHandle. */

typedef enum sw_result {
    SW_RESULT_OK = 0,
    SW_RESULT_NOT_READY = 1,          /* Nothing to do yet, e.g. the surface has no pixel size before layout. */
    SW_RESULT_INVALID_HANDLE = -1,
    SW_RESULT_INVALID_ARGUMENT = -2,
    SW_RESULT_WRONG_MODE = -3,        /* E.g. locking pixels while the surface is in RenderTexture mode. */
    SW_RESULT_TIMEOUT = -4,           /* No buffer became free in time. */
    SW_RESULT_NOT_SUPPORTED = -5,
    SW_RESULT_INVALID_STATE = -6      /* E.g. unlocking without a lock, or a second lock. */
} sw_result;

typedef enum sw_backend { SW_BACKEND_SOFTWARE = 0, SW_BACKEND_OPENGL = 1, SW_BACKEND_VULKAN = 2, SW_BACKEND_METAL = 3, SW_BACKEND_DIRECT3D = 4 } sw_backend;
typedef enum sw_pixel_format { SW_PIXEL_RGBA8888 = 0, SW_PIXEL_BGRA8888 = 1 } sw_pixel_format;
typedef enum sw_alpha_mode { SW_ALPHA_PREMULTIPLIED = 0, SW_ALPHA_UNPREMULTIPLIED = 1, SW_ALPHA_OPAQUE = 2 } sw_alpha_mode;
typedef enum sw_origin { SW_ORIGIN_TOP_LEFT = 0, SW_ORIGIN_BOTTOM_LEFT = 1 } sw_origin;
typedef enum sw_status { SW_STATUS_READY = 0, SW_STATUS_NO_CONTENT = 1, SW_STATUS_FALLBACK = 2, SW_STATUS_UNSUPPORTED = 3, SW_STATUS_ERROR = 4 } sw_status;

typedef struct sw_rect { int32_t x, y, width, height; } sw_rect;

/* One frame's target. Pointers are valid only during the callback or between lock_pixels and unlock_pixels. */
typedef struct sw_render_frame {
    uint32_t struct_size;
    int32_t backend;            /* sw_backend */
    int32_t width, height;
    int32_t pixel_format;       /* sw_pixel_format */
    int32_t alpha_mode;         /* sw_alpha_mode */
    int32_t origin;             /* sw_origin; OpenGL targets are bottom-left */
    int32_t stride;             /* bytes per row of pixels; 0 for GPU targets */
    void* pixels;               /* writable CPU pixels, or NULL for GPU targets */
    void* device;               /* OpenGL: the window's SDL_GLContext (current during the callback) */
    void* get_proc_address;     /* OpenGL: SDL_GL_GetProcAddress, signature void* (*)(const char*) */
    uint64_t texture;           /* OpenGL: color texture name */
    uint32_t texture_target;    /* OpenGL: e.g. GL_TEXTURE_2D */
    uint32_t texture_format;    /* OpenGL: e.g. GL_RGBA8 */
    uint32_t framebuffer;       /* OpenGL: bound FBO with the texture (and depth-stencil, if enabled) attached */
    int32_t buffer_age;         /* frames since these contents were presented; 0 = undefined, redraw everything */
    int64_t frame_number;
    double time_seconds;
    double delta_seconds;
} sw_render_frame;

/* A GPU texture owned by the caller. Fill the fields for one backend; unused fields must be zero. */
typedef struct sw_gpu_texture {
    uint32_t struct_size;       /* sizeof(sw_gpu_texture) */
    int32_t backend;            /* sw_backend, not SOFTWARE */
    int32_t width, height;
    int32_t pixel_format;       /* sw_pixel_format */
    int32_t alpha_mode;         /* sw_alpha_mode */
    int32_t origin;             /* sw_origin; usually BOTTOM_LEFT for OpenGL render targets */
    int32_t mip_mapped;
    uint64_t handle;            /* GL texture name, VkImage, id<MTLTexture>, ID3D12Resource* */
    uint32_t target;            /* OpenGL texture target; 0 = GL_TEXTURE_2D */
    uint32_t native_format;     /* GL sized internal format (0 = GL_RGBA8), VkFormat, DXGI_FORMAT */
    uint32_t layout_or_state;   /* VkImageLayout or D3D12_RESOURCE_STATES when sampled */
    uint32_t queue_family;      /* Vulkan queue family, VK_QUEUE_FAMILY_IGNORED for exclusive images */
    uint64_t memory, memory_offset, memory_size; /* Vulkan VkDeviceMemory binding */
    int32_t level_count, sample_count;
} sw_gpu_texture;

/* Called on the UI thread when the surface renders. Return a negative value to mark the frame as failed. */
typedef int32_t (SW_CALL *sw_render_callback)(void* user_data, const sw_render_frame* frame);
/* Called on the UI thread once Swealium no longer samples a shared texture; the texture may then be destroyed. */
typedef void (SW_CALL *sw_release_callback)(void* user_data);

typedef struct sw_render_surface_api {
    uint32_t struct_size;
    uint32_t version;           /* SW_RENDER_SURFACE_API_VERSION */
    /* Request a render on the next frame. */
    int32_t (SW_CALL *invalidate)(sw_render_surface surface);
    /* Current size in pixels; SW_RESULT_NOT_READY (and zeros) before the first layout. */
    int32_t (SW_CALL *get_pixel_size)(sw_render_surface surface, int32_t* width, int32_t* height);
    /* Lock the next back buffer (pixel-buffer modes). timeout_ms = UINT32_MAX waits forever, 0 never waits. */
    int32_t (SW_CALL *lock_pixels)(sw_render_surface surface, uint32_t timeout_ms, sw_render_frame* frame);
    /* Release the locked buffer; present != 0 shows it. dirty = NULL means everything changed. */
    int32_t (SW_CALL *unlock_pixels)(sw_render_surface surface, int32_t present, const sw_rect* dirty);
    /* Show a texture you own (SharedTexture mode). release may be NULL. */
    int32_t (SW_CALL *set_shared_texture)(sw_render_surface surface, const sw_gpu_texture* texture, sw_release_callback release, void* user_data);
    int32_t (SW_CALL *clear_shared_texture)(sw_render_surface surface);
    /* Register (or with NULL remove) the render callback. */
    int32_t (SW_CALL *set_render_callback)(sw_render_surface surface, sw_render_callback callback, void* user_data);
    /* sw_status of the last frame, or a negative sw_result. */
    int32_t (SW_CALL *get_status)(sw_render_surface surface);
    /* sw_backend of the window the surface last rendered in, or a negative sw_result. */
    int32_t (SW_CALL *get_backend)(sw_render_surface surface);
} sw_render_surface_api;

#if defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L
#define SW_STATIC_ASSERT(condition, message) _Static_assert(condition, message)
#elif defined(__cplusplus) && __cplusplus >= 201103L
#define SW_STATIC_ASSERT(condition, message) static_assert(condition, message)
#endif
#ifdef SW_STATIC_ASSERT
SW_STATIC_ASSERT(sizeof(sw_rect) == 16, "sw_rect layout");
SW_STATIC_ASSERT(sizeof(sw_gpu_texture) == 88, "sw_gpu_texture layout");
SW_STATIC_ASSERT(offsetof(sw_gpu_texture, handle) == 32 && offsetof(sw_gpu_texture, memory) == 56, "sw_gpu_texture layout");
#if INTPTR_MAX == INT64_MAX
SW_STATIC_ASSERT(sizeof(sw_render_frame) == 104, "sw_render_frame layout");
SW_STATIC_ASSERT(offsetof(sw_render_frame, pixels) == 32 && offsetof(sw_render_frame, texture) == 56 && offsetof(sw_render_frame, frame_number) == 80, "sw_render_frame layout");
SW_STATIC_ASSERT(sizeof(sw_render_surface_api) == 80, "sw_render_surface_api layout");
#endif
#endif

#ifdef __cplusplus
}
#endif
#endif /* SWEALIUM_RENDER_SURFACE_H */
