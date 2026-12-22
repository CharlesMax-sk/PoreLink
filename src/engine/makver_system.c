/* Build-time only. makver.f writes the release banner in a fresh directory.
 * build.py runs its two compiler/archive commands directly and retains vertim.o
 * for verification. No rm, shell, compiler or archive tool runs from makver.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int __wrap_system(const char *command)
{
    if (command && (!strcmp(command, "rm -f vertim.f") ||
                    !strcmp(command, "gfortran -c -O vertim.f") ||
                    !strcmp(command, "ar rv hole.a vertim.o") ||
                    !strcmp(command, "rm vertim.o"))) {
        puts(command);
        return 0;
    }
    fputs("Unexpected command in makver.f\n", stderr);
    exit(EXIT_FAILURE);
}
