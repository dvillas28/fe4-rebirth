#include "Snes_Spc.h"

static bool wait_for(Snes_Spc& spc, int port, int value, bool equal = true) {
    short pair[2];
    for (int i = 0; i < 32000; ++i) {
        if ((spc.read_port(0, port) == value) == equal) return true;
        if (spc.play(2, pair)) return false;
    }
    return false;
}

// Each list contains (destination, byte count, word-aligned payload) blocks.
// A zero destination ends the transfer and lets the driver configure the DSP.
static bool transfer(Snes_Spc& spc, const unsigned char* data, int size) {
    short scratch[3200];
    int ack = 0xfd;
    spc.write_port(0, 0, ack);
    while (size >= 4) {
        int target = data[0] + 256 * data[1];
        int count = data[2] + 256 * data[3];
        int padded = (count + 1) & ~1;
        if (padded > size - 4 || !wait_for(spc, 0, ack)) return false;
        int marker = (ack + 4) & 255;
        if (!marker) marker = 1;
        spc.write_port(0, 2, data[0]);
        spc.write_port(0, 3, data[1]);
        spc.write_port(0, 1, marker);
        spc.write_port(0, 0, marker);
        data += 4;
        size -= 4;
        if (!target) {
            if (count || !wait_for(spc, 1, 0xfd, false) || spc.play(3200, scratch)) return false;
            spc.write_port(0, 0, 0);
            spc.write_port(0, 1, 0);
            if (spc.play(3200, scratch) || spc.smp_ram()[0xfff8]) return false;
            if (!size) return true;
            ack = 0xfd;
            spc.write_port(0, 0, ack);
            continue;
        }
        if (!count || !wait_for(spc, 0, marker)) return false;
        for (int offset = 0; offset < padded; offset += 2) {
            if (offset && !wait_for(spc, 0, ack)) return false;
            spc.write_port(0, 2, data[offset]);
            spc.write_port(0, 3, data[offset + 1]);
            spc.write_port(0, 0, (offset + 2) & 255);
            if (!offset) spc.write_port(0, 1, 0);
            ack = offset & 255;
        }
        data += padded;
        size -= padded;
    }
    return false;
}

extern "C" int render_with_registers(const unsigned char* state, int size, const unsigned char* uploads,
                      int length, int command, short* output, int count, unsigned char* registers) {
    Snes_Spc spc;
    if (count < 1600 || spc.init() || spc.load_spc(state, size)) return -1;
    short startup[32000];
    if (spc.play(32000, startup)) return -2;
    if (length && !transfer(spc, uploads, length)) return -5;
    // The CPU writes the low byte to $2142 and the pan to $2143.
    // Bit 16 selects port 2 even for event commands with zero pan.
    int port = command > 255 ? 2 : 0;
    if (port) spc.write_port(0, 3, (command >> 8) & 255);
    spc.write_port(0, port, command & 255);
    if (spc.play(1600, output) || spc.read_port(0, port) != (command & 255)) return -3;
    spc.write_port(0, port, 0);
    if (port) spc.write_port(0, 3, 0);
    // Sample echo at a fixed time. Voice masks can change during a song.
    int checkpoint = count < 192000 ? count : 192000;
    if (spc.play(checkpoint - 1600, output + 1600)) return -4;
    if (registers) {
        for (int i = 0; i < 128; ++i) registers[i] = spc.dsp_register(i);
    }
    // $CB starts both map phases and the towns, whose sequences begin with zero and have less echo.
    // At three seconds the phase of Verdane excludes voice 7, and a town may exclude voice 3.
    int sequence = spc.smp_ram()[0xc500];
    int echo = sequence ? 0x2f : 0x27;
    int voices = spc.dsp_register(0x4d) | (sequence ? 0 : 8);
    if (command == 0xcb && (spc.dsp_register(0x2c) != echo ||
        spc.dsp_register(0x3c) != echo || spc.dsp_register(0x0d) != echo ||
        voices != (sequence == 0x47 ? 0x7f : 0xff) ||
        spc.dsp_register(0x7d) != 5 || spc.dsp_register(0x6d) != 0xd5 ||
        (spc.dsp_register(0x6c) & 0x20))) return -6;
    if (count > checkpoint && spc.play(count - checkpoint, output + checkpoint)) return -4;
    return spc.read_port(0, 3);
}

extern "C" int render(const unsigned char* state, int size, const unsigned char* uploads,
                      int length, int command, short* output, int count) {
    return render_with_registers(state, size, uploads, length, command, output, count, nullptr);
}
