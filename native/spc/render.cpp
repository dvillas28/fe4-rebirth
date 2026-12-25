#include <cstring>
#include "Snes_Spc.h"

// The caller supplies an SPC snapshot at driver entry and a separate upload image.
extern "C" int render(const unsigned char* state, int size, const unsigned char* uploads,
                      const unsigned char* mask, int command, short* output, int count) {
    Snes_Spc spc;
    if (count < 1600 || spc.init() || spc.load_spc(state, size)) return -1;
    // Let the driver finish clearing RAM before installing the data blocks.
    short startup[32000];
    if (spc.play(32000, startup)) return -2;
    for (int i = 0; i < 65536; ++i)
        if (mask[i]) spc.smp_ram()[i] = uploads[i];
    spc.write_port(0, 0, command);
    if (spc.play(1600, output) || spc.read_port(0, 0) != command) return -3;
    spc.write_port(0, 0, 0);
    if (spc.play(count - 1600, output + 1600)) return -4;
    return spc.read_port(0, 3);
}
