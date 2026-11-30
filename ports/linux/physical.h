#ifndef BUDDY_PHYSICAL_H
#define BUDDY_PHYSICAL_H
#include <glib.h>
typedef struct BuddyInput BuddyInput;
typedef void (*BuddySend)(const char *event, gpointer data);
BuddyInput *buddy_input_open(BuddySend send, gpointer data);
void buddy_input_enable(BuddyInput *input, gboolean active);
void buddy_input_close(BuddyInput *input);
#endif
