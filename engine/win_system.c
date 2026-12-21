/* Runtime bridge for the one Unix command on the short-name, single-PDB path.
 * GNU ld --wrap=system leaves libgfortran's argument and flush handling intact.
 * No control card or file content is ever passed to a command interpreter.
 */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int __wrap_system(const char *command)
{
    if (!command || strcmp(command, "date +%d%H%M%S > sr_gseed_tempfile") != 0) {
        fputs("HOLE Windows: unsupported Unix command. Use a fresh directory "
              "and simple, relative filenames for a single PDB.\n", stderr);
        exit(EXIT_FAILURE);
    }

    /* Match date's local calendar day, hour, minute and second plus LF.
     * The original GSEED still reads I8 and deletes this file. Only dRAND
     * decides which integer is handed to the original RAND intrinsic. */
    SYSTEMTIME now;
    GetLocalTime(&now);
    FILE *output = fopen("sr_gseed_tempfile", "wbx");
    if (!output) {
        perror("HOLE Windows: could not create sr_gseed_tempfile");
        exit(EXIT_FAILURE);
    }
    int written = fprintf(output, "%02u%02u%02u%02u\n",
                          (unsigned)now.wDay, (unsigned)now.wHour,
                          (unsigned)now.wMinute, (unsigned)now.wSecond);
    if (fclose(output) || written != 9) {
        fputs("HOLE Windows: failed to write sr_gseed_tempfile.\n", stderr);
        exit(EXIT_FAILURE);
    }
    return 0;
}
