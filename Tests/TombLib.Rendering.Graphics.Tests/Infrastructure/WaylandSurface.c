#include <string.h>
#include <wayland-client.h>

static void bind_compositor(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    struct wl_compositor **compositor = data;

    if (!*compositor && strcmp(interface, wl_compositor_interface.name) == 0)
        *compositor = wl_registry_bind(registry, name, &wl_compositor_interface, 1);
}

static void remove_global(void *data, struct wl_registry *registry, uint32_t name) { }

// The registry listener is only needed during the initial synchronous round trip.
struct wl_surface *create_surface(struct wl_display *display)
{
    static const struct wl_registry_listener listener = { bind_compositor, remove_global };
    struct wl_compositor *compositor = NULL;
    struct wl_registry *registry = wl_display_get_registry(display);

    if (!registry)
        return NULL;

    wl_registry_add_listener(registry, &listener, &compositor);
    int status = wl_display_roundtrip(display);
    wl_registry_destroy(registry);

    if (!compositor)
        return NULL;

    struct wl_surface *surface = status < 0 ? NULL : wl_compositor_create_surface(compositor);
    wl_compositor_destroy(compositor);
    return surface;
}

void destroy_surface(struct wl_surface *surface)
{
    wl_surface_destroy(surface);
}
