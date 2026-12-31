"""What Friendvale's people say. One line per variant; a line may start with a mood that make.py turns into a way of speaking:
calm (nothing written), ! loud, !! shouting, ~ soft or sad, ? surprised. No place, brand or faith is named: the town could be anywhere."""

LINES = {
# Somebody walks up to them.
"greet": """Hey there!
Morning! Well, whatever time it is.
Oh, hello!
Hi! Nice shoes.
Hey, good to see you out and about.
Hello, neighbour.
How's it going?
Hey, you look like you're going somewhere.
Lovely day for a walk, isn't it?
Hi! Don't mind me.
Hey, have we met?
Afternoon. I think. I lost my watch.
There you are! Oh, sorry, wrong person.
Hello, hello!
Hi. I like your style.
Take care out there.""",
"greet_grumpy": """What?
Yes? Can I help you?
I'm in a bit of a hurry.
Not today, please.
Hmm. Hello, I suppose.
You're standing very close.
I haven't had my coffee yet. Be careful.
If you're selling something, I'm broke.""",
# Walked into them.
"bump": """?Oh! Sorry!
Whoops, my fault.
?Hey, careful!
Excuse me!
Oh, pardon me.
?Whoa! Didn't see you there.
Mind your step.
We should stop meeting like this.
Is this pavement not wide enough?
Sorry, sorry, sorry.
?Oof! You're solid.
Personal space, please.""",
"bump_again": """!Hey! Watch where you're going!
!Again? Are you serious?
!Do I look like a door to you?
!Stop pushing me!
!What is your problem?
That's the second time. I'm counting.
!Back off, pal!
!One more time and we'll have a problem.
!Hands to yourself!
!Are you doing this on purpose?""",
# A car goes past far too near.
"near_miss": """!!Whoa! Slow down!
!!Hey! Are you trying to kill me?
!!Watch the road!
!!Learn to drive!
!!There are people here!
!My whole life just flashed by. It was mostly laundry.
!!Use your brakes!
!!That was my foot! Almost!
!Who gave you a licence?
!!Pavement! This is a pavement!
!I felt the wind from that!
!!You maniac!""",
"horn": """!All right, all right, I'm moving!
!Yes, very nice, it makes a noise.
!Honk at yourself!
?You made me jump!
!Relax, will you?
!I heard you the first time!
!Some of us have ears!
Is that a horn or a goose?""",
"crash_seen": """?Ooh. That's going to be expensive.
?Did you see that?
!Is everybody all right?
?That sounded bad.
Well, there goes the bumper.
!Somebody, call a mechanic!
?Oh, that poor car.
I give the parking a two out of ten.
?Good grief! Are you hurt?
And that is why I walk.""",
# Hit by a fist.
"hit": """!Ow! What was that for?
!Hey! That hurt!
!Are you out of your mind?
!Ouch! My nose!
!You hit me! You actually hit me!
!What did I ever do to you?
!Ow! Not the face!
!That's it!
!Stop it! Stop it!
!My jaw! I need that!
!Oh, you're going to regret that.
!Who does that?""",
"provoke": """!Oh, you want to go? Let's go!
!All right. You asked for it.
!Come here, you!
!Nobody hits me and walks away!
!Big mistake, my friend.
!Hold my jacket! Oh, I'm not wearing one.
!You picked the wrong day!
!Let's see what you've got!
!I did three weeks of boxing class!
!Put your hands up!""",
"taunt": """!Come on!
!Is that all you've got?
!Too slow!
!My grandmother hits harder!
!Stand still, will you?
!Had enough?
!Ha! Missed me!
!Keep your guard up!
!You call that a punch?
!Take that!
!And another one!
!I can do this all day! Well, ten minutes.""",
"win": """!And stay down!
!Ha! Who's next?
That's what you get.
!Did everybody see that?
Think about what you did.
My hand really hurts now. Worth it.
Go home. Have a sandwich.
!Undefeated! One and nothing!""",
"give_up": """!Okay, okay! You win!
!Please, no more!
!Stop! I give up!
~I don't want to fight. Please.
!All right! Enough! Enough!
!Not my face! I have a photo tomorrow!
~Just let me go. Please.
!I take it back! I take it all back!
!I'm sorry, all right? I'm sorry!
!Truce! Truce!""",
"scared": """!!Help! Somebody help!
!!Run!
!!Get away from me!
!!Oh no, oh no, oh no!
!!Leave me alone!
!!They've gone mad!
!!I'm too young for this!
!!Not today! Not today!
!!Somebody stop them!
!!Go, go, go!
!!I want my mum!
!!Mayonnaise! It's everywhere! Run!""",
"cower": """~Please don't hurt me.
~I didn't see anything. I didn't see anything.
~Oh dear, oh dear, oh dear.
~Is it over? Tell me when it's over.
~Please, just go away.
~I should have stayed in bed.
~Don't look at me, I'm a statue.
~Breathe. Just breathe.""",
"call_help": """!Hello? Yes! There's a fight in the street!
!Please come quickly! Somebody is hurt!
!No, not ketchup. Mayonnaise. Yes, I'm sure!
!I need help here, right now!
!They're hitting people! For no reason!
!Yes, I'll stay on the line. From far away.
!Send somebody! Send anybody!
!It's an emergency! And a mess!""",
"watch": """?Is that a fight?
?What on earth is going on?
!Hey! Break it up!
!Leave them alone!
?Oh, this is not good.
!Somebody stop this!
?Are they fighting over a parking space?
!Stop it, both of you!
!You two! Behave!
?Should we do something?
!That's enough! Let go!
~I can't watch. Tell me what happens.""",
"help_out": """!Hey! Pick on somebody your own size!
!Leave my friend alone!
!Now you've got two problems!
!Get off them!
!That's my neighbour!
!Not in my street!
!I saw that! You coward!
!Oh no, you don't!""",
# The town's own joke.
"mayo_me": """?Is this... mayonnaise?
?Why am I full of mayonnaise?
!My shirt! This was clean!
?Oh no. I'm leaking lunch.
?It's in my hair! It's in my hair!
Hmm. Actually, not bad. Needs salt.
!I just washed this!
?That came out of me?
?Great. Now I smell like a sandwich.
!Has anybody got a napkin?
?I always knew I was full of something.
Extra creamy. My doctor will be pleased.""",
"mayo_seen": """?Is that mayonnaise on you?
You've got a little something... everywhere.
?What happened to you? Was there a picnic?
You look delicious. I mean, terrible.
Somebody get the bread.
?Oh dear. Do you need a napkin?
That will never come out, you know.
I'm suddenly very hungry.
?Did you lose a fight with a sandwich?
Don't touch me with that.
?Is it the light one or the full fat?
I would see somebody about that.""",
"slip": """!!Whoa, whoa, whoa!
!!Who put mayonnaise here?
!!Not again!
!My dignity!
!!Slippery!
!Who is cleaning this up?
!!Oh, come on!
!I meant to do that!""",
"down": """~Ow. Everything hurts.
~I can see stars. And a bird. Hello, bird.
~I'll just lie here for a bit.
~Ooh, my back.
~Did I win?
~The ground is nice. Cool.
~Five more minutes.
~Somebody tell me it's Friday.""",
"get_up": """Right. I'm up. I'm fine.
~Ooh. Slowly. Slowly.
Nobody saw that. Good.
~I'm getting too old for this.
Okay. Legs work. Good start.
!I'm all right! I'm all right!""",
"last_words": """~Tell them... I was brave.
~It's getting... creamy.
~Somebody... feed my cat.
~I left... the oven on.
~Is that... a light? Or a fridge?
~I should have... worn a helmet.
~Delete... my search history.
~I regret... nothing. Except this.""",
"death_seen": """?Oh no. No, no, no.
!Somebody, help! They're not moving!
~I don't think they're getting up.
?Are they... are they dead?
!What have you done?
~I spoke to them this morning.
!They're gone! They're really gone!
?Hello? Can you hear me? Wake up!
!Murderer!
~This can't be happening.
!Everybody, stay back!
~They never hurt anybody.""",
"sad": """~I can't believe it.
~They were so kind.
~We were going to have lunch.
~Why? Why them?
~I don't know what to say.
~Rest easy, friend.
~I just need a moment.
~The street won't be the same.""",
"sorry": """Oh, I'm so sorry.
That was my fault. Are you all right?
~I didn't mean it. Really.
Are you hurt? Let me see.
Sorry about that. Friends?
No harm done, I hope.""",
# Two people who stop to talk. chat_1 opens, chat_2 answers, chat_3 closes: any of one fits any of the next.
"chat_1": """So I said to him, that's not a dog, that's a rug.
You won't believe what happened to me yesterday.
Have you tried the new place on the corner?
I'm telling you, that pigeon knows my name.
My neighbour has started playing the trumpet. At night.
I bought a plant. It's already judging me.
Did you hear about the car in the garden?
I think I'm going to learn to swim this year.
I had the strangest dream about a sandwich.
Do you ever think about just moving to the hills?
My phone fell in the soup again.
They want to paint the whole street yellow.
I've been walking ten thousand steps a day. Mostly to the fridge.
Somebody keeps leaving mayonnaise on the pavement.
Guess who I saw at the market.
I finally fixed the washing machine. Now the lights don't work.
My sister is getting married! Again!
I'm thinking of getting a haircut. A brave one.""",
"chat_2": """No! Really?
You're joking.
I knew it. I always knew it.
And then what happened?
That's exactly what my brother said.
Well, that explains a lot.
Honestly, I would have done the same.
Oh, that's brilliant.
You should write a book.
I don't believe a word of it.
Hmm. I'm not sure that's legal.
That sounds expensive.
Wait, start again. From the beginning.
Good for you!
And nobody said anything?
Ha! Only you.
Okay, but why?
I would pay to see that.""",
"chat_3": """Anyway, I have to run.
That's the short version.
So that was my Tuesday.
We should do lunch some time.
Don't tell anybody I told you.
And that's why I don't have a cat.
Well, life goes on.
Same time tomorrow?
You had to be there.
Let's never speak of it again.
But enough about me.
I still think about it.""",
"phone": """Yes, mum. Yes. I'm eating.
No, I'm on my way. I'm practically there.
Hold on, you're breaking up. No, not us. The line.
I'm standing right in front of it. Which door?
Two eggs, some milk, and the good cheese.
I told you, it was like that when I found it.
Okay. Okay. Okay. Bye. No, you hang up.
Can I call you back? Somebody is looking at me.
No, the other left.
Yes, I would like to complain about my complaint.
I'll be five minutes. Maybe an hour.
What do you mean, it's today?""",
"laugh_line": """Ha! That's a good one!
Oh, that made my day.
Stop it, my sides hurt!
Did you see that? Wonderful!
I needed that.
Do it again!""",
}
