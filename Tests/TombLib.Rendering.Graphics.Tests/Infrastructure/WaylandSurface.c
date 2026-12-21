#include <stdbool.h>
#include <stdlib.h>
#include <string.h>
#include <wayland-client.h>
#include "xdg-shell.h"

struct window
{
    struct wl_compositor *compositor;
    struct wl_surface *surface;
    struct xdg_wm_base *shell;
    struct xdg_surface *role;
    struct xdg_toplevel *toplevel;
    bool configured;
};

static void ping(void *data, struct xdg_wm_base *shell, uint32_t serial)
{
    xdg_wm_base_pong(shell, serial);
}

static void bind_global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    static const struct xdg_wm_base_listener listener = { .ping = ping };
    struct window *window = data;

    if (!window->compositor && strcmp(interface, wl_compositor_interface.name) == 0)
        window->compositor = wl_registry_bind(registry, name, &wl_compositor_interface, 1);
    else if (!window->shell && strcmp(interface, xdg_wm_base_interface.name) == 0)
    {
        window->shell = wl_registry_bind(registry, name, &xdg_wm_base_interface, 1);
        if (window->shell)
            xdg_wm_base_add_listener(window->shell, &listener, window);
    }
}

static void remove_global(void *data, struct wl_registry *registry, uint32_t name) { }

static void configure(void *data, struct xdg_surface *role, uint32_t serial)
{
    struct window *window = data;
    xdg_surface_ack_configure(role, serial);
    window->configured = true;
}

static void release_window(struct window *window)
{
    if (window->toplevel)
        xdg_toplevel_destroy(window->toplevel);
    if (window->role)
        xdg_surface_destroy(window->role);
    if (window->surface)
        wl_surface_destroy(window->surface);
    if (window->shell)
        xdg_wm_base_destroy(window->shell);
    if (window->compositor)
        wl_compositor_destroy(window->compositor);

    free(window);
}

struct wl_surface *create_surface(struct wl_display *display, int mapped)
{
    static const struct wl_registry_listener globals = { bind_global, remove_global };
    static const struct xdg_surface_listener events = { .configure = configure };
    struct window *window = calloc(1, sizeof(*window));

    if (!window)
        return NULL;

    struct wl_registry *registry = wl_display_get_registry(display);
    if (!registry)
        goto failed;

    wl_registry_add_listener(registry, &globals, window);
    int status = wl_display_roundtrip(display);
    wl_registry_destroy(registry);

    if (status < 0 || !window->compositor || !window->shell)
        goto failed;

    window->surface = wl_compositor_create_surface(window->compositor);
    if (!window->surface)
        goto failed;

    wl_surface_set_user_data(window->surface, window);

    if (!mapped)
        return window->surface;

    window->role = xdg_wm_base_get_xdg_surface(window->shell, window->surface);
    if (!window->role)
        goto failed;

    xdg_surface_add_listener(window->role, &events, window);
    window->toplevel = xdg_surface_get_toplevel(window->role);
    if (!window->toplevel)
        goto failed;

    // A mapped window receives the frame callbacks required for repeated FIFO presentation.
    wl_surface_commit(window->surface);
    while (!window->configured)
    {
        if (wl_display_dispatch(display) < 0)
            goto failed;
    }

    return window->surface;

failed:
    release_window(window);
    return NULL;
}

void destroy_surface(struct wl_surface *surface)
{
    release_window(wl_surface_get_user_data(surface));
}
