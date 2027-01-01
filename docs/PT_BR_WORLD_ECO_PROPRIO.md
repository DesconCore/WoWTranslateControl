# Revert: world channel own message

Reverted at Alan request on 2027-01-01. The /5 world problem affected only one character; another character worked, so it was that character configuration, not the translator.

This restores patches/335/src/driver_lua.h and patches/x64/src/driver_lua.h exactly as in 99680bc (before 7e12f31). The NormalizeChannelTarget and own-echo watchdog from 7e12f31 are removed. This file replaces PT_BR_WORLD_ECO_PROPRIO.md because file-push publishing does not delete files.
