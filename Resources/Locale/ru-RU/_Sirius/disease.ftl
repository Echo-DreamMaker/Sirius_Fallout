# #Sirius Add: localization of the Sirius disease mechanic.

# #Sirius Change: descriptions tell players what a disease feels like, not its internal numbers.
sirius-disease-cold-name = Простуда
sirius-disease-cold-desc = Обычная болезнь. Развивается после долгого пребывания в сырости.
sirius-disease-flu-name = Грипп
sirius-disease-flu-desc = Заразный вирус, передающийся через воду. Даёт жар, ломоту и кашель, в тяжёлой форме опасен. Помогают вакцина, постельный режим, питьё и горячая еда.
sirius-disease-rabies-name = Бешенство
sirius-disease-rabies-desc = Смертельный вирус диких зверей. Заражает при укусе и толкает больного на агрессию. Экстренно лечится вакциной, антибиотиками или мытьём с мылом.
sirius-disease-chickenpox-name = Ветряная оспа
sirius-disease-chickenpox-desc = Вирус с сыпью и лихорадкой. Переносят дикие гули, распространяется и по воздуху, и при тесном контакте. Лечится мазью, антигистаминным, душем без мыла, питьём и отдыхом.
sirius-disease-infection-name = Заражение ран
sirius-disease-infection-desc = Гниение повреждённой конечности. Прогресс и иммунитет рассчитываются отдельно для каждой части тела.
sirius-disease-cirrhosis-name = Цирроз печени
sirius-disease-cirrhosis-desc = Болезнь органа. Развивается от длительного злоупотребления алкоголем или наркотиками.

sirius-disease-cold-symptom = Дрожь. Пора бы выпить чего-то горячего.
sirius-disease-flu-symptom = Жар, ломота в теле и кашель.
sirius-disease-flu-examine-mild = Похоже, он неважно себя чувствует и время от времени кашляет.
sirius-disease-flu-examine-severe = У него подозрительно жёлтая кожа, он непрерывно кашляет и едва держится на ногах.
sirius-disease-rabies-symptom = Вы рычите и стискиваете зубы, пальцы сами сжимаются в кулаки.
sirius-disease-rabies-examine-mild = Он неважно себя чувствует, смотрит дико и размахивает руками.
sirius-disease-rabies-examine-severe = У него пена изо рта, он рычит и бьёт наугад всех, кто рядом.
sirius-disease-chickenpox-symptom = Сыпь чешется, жар и ломота в теле.
sirius-disease-chickenpox-examine-mild = Он неважно себя чувствует, на коже видна сыпь.
sirius-disease-chickenpox-examine-severe = У него подозрительно жёлтая кожа, сыпь и высокая температура.
sirius-disease-evolution-name = Вирус рукотворной эволюции
sirius-disease-evolution-desc = Передаётся с мутирующей кровью. Даёт необычную силу, но постепенно меняет тело и разум. Лечится вакциной или сильным кровотечением.
sirius-disease-evolution-symptom = Кровь горячит жилы, мышцы напрягаются и шипят от новой силы.
sirius-disease-evolution-examine-mild = Он неважно себя чувствует, но выглядит необычно сильным.
sirius-disease-evolution-examine-severe = У него подозрительно жёлтая кожа, бугрятся мышцы и расширены зрачки.
sirius-reagent-mutating-blood-name = мутирующая кровь
sirius-reagent-mutating-blood-desc = Кровь, изменённая вирусом рукотворной эволюции.
ent-SiriusMutantBloodpack = пакет мутирующей крови
    .desc = Переливание этой крови заражает вирусом рукотворной эволюции.
sirius-disease-evolution-transform-self = Ваше тело перестраивается — вы становитесь супермутантом!
sirius-disease-evolution-transform-others = { $target } превращается в супермутанта!

# #Sirius Change: the furry virus is a strange illness, not a description of who inflicted it.
sirius-disease-furry-name = Фурри вирус
sirius-disease-furry-desc = Редкий вирус, меняющий речь и внешность. Заставляет пищать и щелкать клыками, а в тяжёлой форме отращивает ушки и хвост. На летальном пороге с вероятностью 50% превращает в вульпканина. Лечится тремя единицами теобромина.
sirius-disease-furry-transform-self = Ваше тело перестраивается — вы становитесь вульпканином!
sirius-disease-furry-transform-others = { $target } превращается в вульпканина!
sirius-disease-furry-symptom = Язык сам собой выговаривает "OwO", а в рту щелкают клыки.
sirius-disease-furry-fangs = Во рту появились клыки — непривычно щёлкать ими при разговоре.
sirius-disease-furry-examine-mild = Он неважно себя чувствует и произносит странные "OwO" и "UwU".
sirius-disease-furry-examine-severe = У него подозрительно жёлтая кожа, клыки, ушки и хвост вульпканина.
sirius-disease-furry-verb-name = Милый
sirius-disease-furry-verb-1 = пищит
sirius-disease-furry-verb-2 = мяукает
sirius-disease-furry-verb-3 = щебечет
sirius-disease-furry-verb-4 = визжит
sirius-disease-furry-phrase-1 = OwO, что это?!
sirius-disease-furry-phrase-2 = UwU, мне немного страшно.
sirius-disease-furry-phrase-3 = Нyam-nyam~
sirius-disease-furry-phrase-4 = Хвост сам виляет, uwu.
sirius-disease-furry-phrase-5 = Давай дружить, >w<!
admin-smite-sirius-furry-virus-description = Заражает цель фурри вирусом.
sirius-disease-infection-symptom = Рана болит и гноится.
sirius-disease-cirrhosis-symptom = Печень ноет, голова плывет.

sirius-disease-contracted = Вы подхватили: { $disease }
sirius-disease-cured = Вы вылечились от: { $disease }
# #Sirius Change: names are no longer shown on examine; this key is kept for old clients.
sirius-disease-examine = [color=#a82424]Болен:[/color] { $diseases }

# #Sirius Add: virus stages and health analyzer output.
sirius-virus-stage-incubation = инкубационный период
sirius-virus-stage-mild = лёгкая форма
sirius-virus-stage-severe = тяжёлая форма
sirius-virus-analyzer-line = [color=#a82424]Вирус:[/color] { $disease } — { $stage }, тики { $ticks }/{ $death }

# #Sirius Change: full analyzer report for every disease category.
sirius-disease-category-disease = болезнь
sirius-disease-category-virus = вирус
sirius-disease-category-infection = заражение
sirius-disease-category-organ = болезнь органа
sirius-disease-stage-generic = стадия { $stage } из { $total }
sirius-disease-progress-virus = тики { $ticks }/{ $death }
sirius-disease-progress-time = { $seconds } с
sirius-disease-analyzer-line = [color=#a82424]{ $category }:[/color] { $disease } — { $stage }; { $progress }. { $description } Лечение: { $cures }
sirius-disease-analyzer-no-cure = нет известных средств
sirius-cure-time = самоизлечение за { $seconds } с
sirius-cure-time-random = самоизлечение за { $min }–{ $max } с
sirius-cure-reagent = реагент { $reagent } ({ $amount }+)
sirius-cure-home = постельный режим, питьё и еда
sirius-cure-low-blood = обезкровливание до { $fraction }
sirius-cure-no-radiation = выведение радиации
sirius-cure-washed = мытьё с мылом (чистота { $cleanliness }+)
sirius-cure-ointment = мазь
sirius-cure-shower = душ без мыла
sirius-cure-unknown = неизвестно

alerts-sirius-disease-name = Болезнь
alerts-sirius-disease-desc = У персонажа есть активная болезнь.
alerts-sirius-vaccination-name = Прививка
alerts-sirius-vaccination-desc = Организм вырабатывает иммунитет. Если за это время заразиться, прививка не сработает.

# #Sirius Add: blood sample, analyzer and five-dose vaccinator chain.
sirius-disease-blood-sample-name = проба крови
sirius-disease-blood-sample-desc = Одноразовая проба, взятая у заражённого персонажа.
sirius-disease-vaccine-name = вакцина
sirius-disease-vaccine-desc = Шприц, дающий полный иммунитет к одному вирусу.
sirius-disease-vaccinator-name = вакцинатор
sirius-disease-vaccinator-desc = Из проанализированной пробы крови готовит пять доз вакцины.

sirius-disease-sample-used = Проба уже использована.
sirius-disease-sample-no-virus = У этого персонажа нет вируса.
sirius-disease-sample-collecting = Берём пробу крови...
sirius-disease-sample-collected = Проба крови взята.
sirius-disease-analysis-no-sample = Нужен образец крови с вирусом.
sirius-disease-analysis-already = Проба уже проанализирована.
sirius-disease-analysis-started = Изучаем пробу...
sirius-disease-analysis-finished = Проба проанализирована.
sirius-disease-vaccinator-no-sample = Нужен проанализированный образец крови.
sirius-disease-vaccinator-busy = Вакцинатор уже работает.
sirius-disease-vaccinator-started = Готовим пять доз вакцины...
sirius-disease-vaccinator-finished = Вакцина готова — пять доз.
sirius-disease-vaccine-named = вакцина от { $disease }
sirius-disease-vaccine-empty = Вакцина уже пуста.
sirius-disease-vaccine-injected = Вакцина введена.

# #Sirius Add: prophylactic vaccinations take five minutes and fail if the virus is already active.
sirius-disease-vaccination-influenza-name = прививка от гриппа
sirius-disease-vaccination-influenza-desc = Прививка, которая выработает иммунитет к гриппу, если за пять минут не заразиться им снова.
sirius-disease-vaccination-rabies-name = прививка от бешенства
sirius-disease-vaccination-rabies-desc = Прививка, которая выработает иммунитет к бешенству, если за пять минут не заразиться им снова.
sirius-disease-vaccination-chickenpox-name = прививка от ветряной оспы
sirius-disease-vaccination-chickenpox-desc = Прививка, которая выработает иммунитет к ветряной оспе, если за пять минут не заразиться ею снова.
sirius-disease-vaccination-evolution-name = прививка от вируса эволюции
sirius-disease-vaccination-evolution-desc = Прививка, которая выработает иммунитет к вирусу эволюции, если за пять минут не заразиться им снова.
sirius-disease-vaccination-empty = Прививка уже пуста.
sirius-disease-vaccination-injected = Прививка сделана. Иммунитет появится позже.
sirius-disease-vaccination-refused = Прививка не подействует: персонаж уже заражён или иммунен.
sirius-disease-vaccination-started = Организм начинает вырабатывать иммунитет к { $disease }...
sirius-disease-vaccination-ready = Иммунитет к { $disease } выработан.
sirius-disease-vaccination-lost = Прививка не удалась: вирус уже в организме.

# #Sirius Add: per-limb wound infection.
sirius-wound-itch = { $part } чешется.
sirius-wound-examine = [color=#a82424]Заражение ({ $level } ур.):[/color] { $parts }
sirius-wound-immune = { $part } выработала иммунитет к заражению.
sirius-wound-cured = Заражение полностью отступило.
sirius-wound-analyzer-line = [color=#a82424]Заражение:[/color] { $part } — стадия { $stage }, тики { $ticks }/100, иммунитет { $immunity }/100 ({ $status }), лечение: { $treatment }
sirius-wound-active-status = активно
sirius-wound-immune-status = иммунитет
sirius-wound-treatment-none = не проведено
sirius-wound-treatment-partial = частичное
sirius-wound-treatment-full = полное

# #Sirius Add: organ infections — analyzer-only, drug-gated immunity.
sirius-organ-itch = { $organ } ноет.
sirius-organ-immune = { $organ } выработала иммунитет к заражению.
sirius-organ-cured = Заражение органа полностью отступило.
sirius-organ-analyzer-line = [color=#a82424]Заражение органа:[/color] { $organ } в { $part } — стадия { $stage }, тики { $ticks }/100, иммунитет { $immunity }/100 ({ $status }), лечение: { $treatment }

# #Sirius Change: expanded disease roster descriptions avoid raw stats.
sirius-disease-radiation-name = Лучевая болезнь
sirius-disease-radiation-desc = Слабость и упадок сил, пока организм не очистится от радиации.
sirius-disease-brain-name = Болезнь мозга
sirius-disease-brain-desc = Болезнь органа, поражающая разум. Переносится укусами заражённых насекомых.
sirius-disease-dysentery-name = Дизентерия
sirius-disease-dysentery-desc = Вызывает обезвоживание. Подхватывается с сырой едой, тухлым мясом или заражённой водой.
sirius-disease-concussion-name = Контузия
sirius-disease-concussion-desc = Краткая потеря координации после травмы.
sirius-disease-ulcers-name = Плачущие язвы
sirius-disease-ulcers-desc = Любая рана начинает кровоточить и плохо заживает.
sirius-disease-heat-name = Приступы жара
sirius-disease-heat-desc = Внезапный жар выбивает из сил.
sirius-disease-lungs-name = Слизь в легких
sirius-disease-lungs-desc = Болезнь органа, затрудняющая дыхание и движение.
sirius-disease-tremors-name = Трясучка
sirius-disease-tremors-desc = Дрожание рук мешает меткой стрельбе.
sirius-disease-radworms-name = Рад-черви
sirius-disease-radworms-desc = Паразиты усиливают действие радиации.
sirius-disease-plague-name = Чума
sirius-disease-plague-desc = Тяжёлая болезнь, ослабляющая все способности.
sirius-disease-swampgas-name = Болотные газы
sirius-disease-swampgas-desc = Испарения болот мешают общению. Проходит само со временем.
sirius-disease-itch-name = Болотная чесотка
sirius-disease-itch-desc = Нестерпимый зуд мешает двигаться. Заражают матрасы на голой земле.
sirius-disease-joint-name = Зажим в суставе
sirius-disease-joint-desc = Сустав болит, ближний бой становится медленнее.
sirius-disease-nogohlop-name = Ногохлоп
sirius-disease-nogohlop-desc = Болезнь, от которой слабеют мышцы.
sirius-disease-jelly-name = Желепалец
sirius-disease-jelly-desc = Пальцы не слушаются — любые действия занимают дольше.
sirius-disease-ears-name = Заложенность в ушах
sirius-disease-ears-desc = Слух притуплён, ориентироваться сложнее.
sirius-disease-iglespin-name = Иглоспин
sirius-disease-iglespin-desc = Коли ломит, шаг становится медленнее.
sirius-disease-boneworms-name = Косточерви
sirius-disease-boneworms-desc = Паразиты делают кости хрупкими.
sirius-disease-bloodworms-name = Кровочерви
sirius-disease-bloodworms-desc = Паразиты в крови делают больнее любые раны.
sirius-disease-fever-name = Лихорадка
sirius-disease-fever-desc = Жар сбивает точность удара.
sirius-disease-parasites-name = Паразиты
sirius-disease-parasites-desc = Постоянно хочется есть.
sirius-disease-pustules-name = Сияющие пустулы
sirius-disease-pustules-desc = Ранения вымывают радиацию из организма.
sirius-disease-upies-name = Упсики
sirius-disease-upies-desc = Невезение преследует повсюду.

# #Sirius Add: disease protection line in the armor examine details.
sirius-armor-examine-disease = - [color=green]Защита от болезней[/color]: [color=lightblue]{ $value }%[/color].
