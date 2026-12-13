pointing-chat-point-at-self = points at themselves
pointing-chat-point-at-other = points at {$other}

misfits-chat-offer-handoff = hands {$item} to {$target}

misfits-chat-carry-pickup = picks up {$carried}
misfits-chat-carry-drop = puts down {$carried}
misfits-chat-carry-throw = throws {$victim}
misfits-chat-double-grab-throw = hurls {$victim} across the room

misfits-chat-slave-collar-removing = removes a slave collar from { $target }.
misfits-chat-prisoner-bracelet-removing = removes an ankle bracelet from { $target }.

misfits-chat-struggle-carried = struggles against {$carrier}'s grip
misfits-chat-locker-struggle = struggles inside {$container}
misfits-chat-locker-breakout = breaks out of {$container}

misfits-chat-inject-other = injects {$target} with {$item}

misfits-chat-cuff-applied = restrains {$target}
misfits-chat-cuff-self = restrains themselves

misfits-chat-strip-remove = removes {$item} from {$target}
misfits-chat-strip-victim-remove = {$item} removed by {$user}
misfits-chat-gag-apply = gags {$target} with {$item}
misfits-chat-gag-victim = is gagged by {$user} with {$item}

misfits-chat-terminal-use = uses the {$terminal} terminal

misfits-currency-no-currency = You have no currency to deposit.
misfits-currency-insufficient = Not enough currency!
misfits-currency-unsupported-type = Only bottlecaps can be deposited.
misfits-currency-still-loading = The wallet is still loading, please try again in a second.

misfits-currency-deposited =
    { $amount ->
        [one] Deposited {$amount} { $type ->
            [bottlecaps] bottlecap
            [ncr-dollars] NCR dollar
            [legion-denarii] Legion denarius
            [prewar-money] pre-war money
           *[other] { $type }
        }
       *[other] Deposited {$amount} { $type ->
            [bottlecaps] bottlecaps
            [ncr-dollars] NCR dollars
            [legion-denarii] Legion denarii
            [prewar-money] pre-war money
           *[other] { $type }
        }
    }. Total: {$total}

misfits-currency-withdrew =
    { $amount ->
        [one] Withdrew {$amount} { $type ->
            [bottlecaps] bottlecap
            [ncr-dollars] NCR dollar
            [legion-denarii] Legion denarius
            [prewar-money] pre-war money
           *[other] { $type }
        }
       *[other] Withdrew {$amount} { $type ->
            [bottlecaps] bottlecaps
            [ncr-dollars] NCR dollars
            [legion-denarii] Legion denarii
            [prewar-money] pre-war money
           *[other] { $type }
        }
    }.

spear-block-embedded-emote = deflects {$spear} from {$thrower}, embedding it in their {$shield}
spear-block-deflected-emote = deflects {$spear} from {$thrower}, sending it to the ground

misfits-chat-grab-start = grabs {$grabbed}

misfits-chat-blocking-start = raises {$shield}
misfits-chat-blocking-stop = lowers {$shield}

misfits-chat-power-armor-close = locks into {$armor}
misfits-chat-power-armor-open = disengages {$armor}
misfits-chat-power-armor-brace-activate = locks {$armor} servos and braces for fire
misfits-chat-power-armor-brace-deactivate = releases {$armor} servos and resumes movement

power-armor-brace-cant-here = You cannot brace here.

misfits-chat-gib-body-1 = bursts into gore.
misfits-chat-gib-body-2 = is torn apart in a shower of blood.
misfits-chat-gib-body-3 = splatters into wet chunks of viscera.
misfits-chat-gib-part-1 = their {$part} is blown apart.
misfits-chat-gib-part-2 = loses their {$part} in a spray of blood.
misfits-chat-gib-part-3 = their {$part} is torn into bloody pieces.

misfits-chat-double-grab-cinch = pins {$victim} in a tight hold
misfits-chat-double-grab-resist = breaks free from {$carrier}'s grip
misfits-chat-double-grab-gasp = gasps for air

misfits-emote-clump = {$message} (x{$count})
