pointing-chat-point-at-self = указывает на себя
pointing-chat-point-at-other = указывает на {$other}

misfits-chat-offer-handoff = руки от {$item} до {$target}

misfits-chat-carry-pickup = берет {$carried}
misfits-chat-carry-drop = кладет {$carried}
misfits-chat-carry-throw = выдает {$victim}
misfits-chat-double-grab-throw = швыряет {$victim} через комнату

misfits-chat-slave-collar-removing = снимает рабский ошейник с { $target }.
misfits-chat-prisoner-bracelet-removing = снимает браслет с лодыжки { $target }.

misfits-chat-struggle-carried = борется с хваткой {$carrier}
misfits-chat-locker-struggle = борьба внутри {$container}
misfits-chat-locker-breakout = вырывается из {$container}

misfits-chat-inject-other = вводит {$target} с {$item}

misfits-chat-cuff-applied = сдерживает {$target}
misfits-chat-cuff-self = сдерживает себя

misfits-chat-strip-remove = удаляет {$item} из {$target}
misfits-chat-strip-victim-remove = {$item} удален {$user}
misfits-chat-gag-apply = притыкается к {$target} с помощью {$item}
misfits-chat-gag-victim = ему затыкают рот с помощью {$item} {$user}

misfits-chat-terminal-use = использует терминал {$terminal}

misfits-currency-no-currency = У вас нет валюты для депозита.
misfits-currency-insufficient = Недостаточно валюты!
misfits-currency-unsupported-type = Сдавать можно только крышки от бутылок.
misfits-currency-still-loading = Кошелёк ещё загружается, попробуйте через секунду.

misfits-currency-deposited =
    { $amount ->
        [one] Зачислено {$amount} { $type ->
            [bottlecaps] крышка
            [ncr-dollars] доллар НКР
            [legion-denarii] денарий Легиона
            [prewar-money] довоенная деньга
           *[other] { $type }
        }
        [few] Зачислено {$amount} { $type ->
            [bottlecaps] крышки
            [ncr-dollars] доллара НКР
            [legion-denarii] денария Легиона
            [prewar-money] довоенные деньги
           *[other] { $type }
        }
       *[other] Зачислено {$amount} { $type ->
            [bottlecaps] крышек
            [ncr-dollars] долларов НКР
            [legion-denarii] денариев Легиона
            [prewar-money] довоенных денег
           *[other] { $type }
        }
    }. Итого: {$total}

misfits-currency-withdrew =
    { $amount ->
        [one] Списано {$amount} { $type ->
            [bottlecaps] крышка
            [ncr-dollars] доллар НКР
            [legion-denarii] денарий Легиона
            [prewar-money] довоенная деньга
           *[other] { $type }
        }
        [few] Списано {$amount} { $type ->
            [bottlecaps] крышки
            [ncr-dollars] доллара НКР
            [legion-denarii] денария Легиона
            [prewar-money] довоенные деньги
           *[other] { $type }
        }
       *[other] Списано {$amount} { $type ->
            [bottlecaps] крышек
            [ncr-dollars] долларов НКР
            [legion-denarii] денариев Легиона
            [prewar-money] довоенных денег
           *[other] { $type }
        }
    }.

spear-block-embedded-emote = отклоняет {$spear} {$thrower}, встраивая его в их {$shield}
spear-block-deflected-emote = отклоняет {$spear} {$thrower}, отправляя его на землю

misfits-chat-grab-start = хватает {$grabbed}

misfits-chat-blocking-start = повышает {$shield}
misfits-chat-blocking-stop = снижает {$shield}

misfits-chat-power-armor-close = блокируется в {$armor}
misfits-chat-power-armor-open = отключает {$armor}
misfits-chat-power-armor-brace-activate = блокирует сервоприводы {$armor} и готовится к огню
misfits-chat-power-armor-brace-deactivate = отпускает сервомоторы {$armor} и возобновляет движение

power-armor-brace-cant-here = Здесь нельзя напрячься.

misfits-chat-gib-body-1 = взрывается на потроха.
misfits-chat-gib-body-2 = разрывается ливнем крови.
misfits-chat-gib-body-3 = разлетается на части влажными брызгами внутренностей.
misfits-chat-gib-part-1 = их {$part} сильно разлетелось на части.
misfits-chat-gib-part-2 = теряет свой {$part} в брызгах крови.
misfits-chat-gib-part-3 = их {$part} разорвано на кровавые куски.

misfits-chat-double-grab-cinch = булавки {$victim} крепко держите
misfits-chat-double-grab-resist = вырывается из хватки {$carrier}
misfits-chat-double-grab-gasp = хватает воздух

misfits-emote-clump = {$message} (x{$count})
