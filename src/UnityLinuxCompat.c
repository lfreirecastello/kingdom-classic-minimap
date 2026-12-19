#define _GNU_SOURCE
#include <dlfcn.h>
#include <stdio.h>
#include <string.h>
#include <unistd.h>
#include <pthread.h>

typedef size_t (*read_func)(void *, size_t, size_t, FILE *);
static read_func original_fread;
static pthread_once_t resolve_once = PTHREAD_ONCE_INIT;

static void resolve_fread(void)
{
    original_fread = (read_func)dlsym(RTLD_NEXT, "fread");
}

size_t fread(void *buffer, size_t size, size_t count, FILE *stream)
{
    pthread_once(&resolve_once, resolve_fread);
    size_t result = original_fread(buffer, size, count, stream);
    const char *reported = "/proc/self/exe";
    size_t length = strlen(reported);
    /* Unity 5.3 resolves another process's argv[0] relative to itself.
       Only rewrite this exact Chromium argv[0] read from proc cmdline. */
    if (size && result >= (length + 1 + size - 1) / size &&
        memcmp(buffer, reported, length) == 0 &&
        ((const char *)buffer)[length] == '\0')
    {
        char descriptor[64], path[256];
        snprintf(descriptor, sizeof descriptor, "/proc/self/fd/%d", fileno(stream));
        ssize_t bytes = readlink(descriptor, path, sizeof path - 1);
        if (bytes > 0)
        {
            path[bytes] = '\0';
            size_t path_length = strlen(path);
            if (strncmp(path, "/proc/", 6) == 0 && path_length >= 8 &&
                strcmp(path + path_length - 8, "/cmdline") == 0)
                memcpy(buffer, "/proc/none/exe", length);
        }
    }
    return result;
}
