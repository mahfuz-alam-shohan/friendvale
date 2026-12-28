# Friendvale.Online

Online play: talks to the server room, joins and leaves, sends and receives player movement and changes.
Nothing else references this module (`autoReferenced` is off), and the game must run with it switched off.
It starts itself from its own bootstrap only when online play is turned on.
