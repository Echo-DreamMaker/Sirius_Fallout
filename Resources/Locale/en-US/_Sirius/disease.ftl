# #Sirius Add: localization of the Sirius disease mechanic.

# #Sirius Change: descriptions tell players what a disease feels like, not its internal numbers.
sirius-disease-cold-name = Common Cold
sirius-disease-cold-desc = An ordinary illness caught after spending too long in the wet and cold.
sirius-disease-flu-name = Influenza
sirius-disease-flu-desc = A contagious virus spread through water. It brings fever, aches and coughing, and can be dangerous when severe. A vaccine, bed rest, plenty of fluids and hot food all help.
sirius-disease-rabies-name = Rabies
sirius-disease-rabies-desc = A deadly virus carried by wild animals. It infects through bites and drives the sick into aggression. A vaccine, antibiotics or washing with soap can save the victim if applied in time.
sirius-disease-chickenpox-name = Chickenpox
sirius-disease-chickenpox-desc = A virus with a rash and fever. Wild ghouls carry it, but it also travels through the air and by close contact. Ointment, an antihistamine, a plain shower, food, drink and rest all help.
sirius-disease-infection-name = Wound Infection
sirius-disease-infection-desc = A damaged limb rots. Progress and immunity are tracked separately for each body part.
sirius-disease-cirrhosis-name = Liver Cirrhosis
sirius-disease-cirrhosis-desc = An organ disease caused by long-term alcohol or drug abuse.

sirius-disease-cold-symptom = You shiver. Something warm would help.
sirius-disease-flu-symptom = Fever, body aches and coughing.
sirius-disease-flu-examine-mild = He does not look well and coughs from time to time.
sirius-disease-flu-examine-severe = His skin looks suspiciously yellow; he coughs constantly and can barely stand.
sirius-disease-rabies-symptom = You growl and grind your teeth, your fingers curling into fists.
sirius-disease-rabies-examine-mild = He looks unwell, stares wildly and keeps waving his hands.
sirius-disease-rabies-examine-severe = Foam at his mouth, he growls and strikes out at anyone nearby.
sirius-disease-chickenpox-symptom = The rash itches; fever and body aches follow.
sirius-disease-chickenpox-examine-mild = He does not look well and has a rash.
sirius-disease-chickenpox-examine-severe = His skin looks suspiciously yellow, with a rash and a high fever.
sirius-disease-evolution-name = Engineered Evolution Virus
sirius-disease-evolution-desc = Spread through mutating blood transfusions. It grants strange strength but gradually changes the body and mind. A vaccine or severe blood loss can stop it.
sirius-disease-evolution-symptom = The blood burns in your veins; your muscles tighten with strange new strength.
sirius-disease-evolution-examine-mild = He does not look well, but seems unnaturally strong.
sirius-disease-evolution-examine-severe = His skin looks suspiciously yellow, his muscles bulge and his pupils are dilated.
sirius-reagent-mutating-blood-name = mutating blood
sirius-reagent-mutating-blood-desc = Blood altered by the engineered evolution virus.
ent-SiriusMutantBloodpack = mutating blood pack
    .desc = Transfusing this blood spreads the engineered evolution virus.
sirius-disease-evolution-transform-self = Your body remakes itself — you are becoming a super mutant!
sirius-disease-evolution-transform-others = { $target } is turning into a super mutant!

# #Sirius Change: the furry virus is a strange illness, not a description of who inflicted it.
sirius-disease-furry-name = Furry Virus
sirius-disease-furry-desc = A rare virus that changes speech and appearance. It forces high-pitched chatter and clicking fangs, and severe cases grow ears and a tail. Theobromine is a known cure.
sirius-disease-furry-symptom = Your tongue keeps saying "OwO" and fangs click in your mouth.
sirius-disease-furry-fangs = Fangs have appeared in your mouth; they click oddly when you talk.
sirius-disease-furry-examine-mild = He does not look well and keeps saying strange "OwO" and "UwU".
sirius-disease-furry-examine-severe = His skin looks suspiciously yellow, with fangs, Vulpkanin ears and a tail.
sirius-disease-furry-verb-name = Cute
sirius-disease-furry-verb-1 = squeaks
sirius-disease-furry-verb-2 = meows
sirius-disease-furry-verb-3 = chirps
sirius-disease-furry-verb-4 = yips
sirius-disease-furry-phrase-1 = OwO, what is that?!
sirius-disease-furry-phrase-2 = UwU, I'm a little scared.
sirius-disease-furry-phrase-3 = Nyam-nyam~
sirius-disease-furry-phrase-4 = My tail keeps wagging, uwu.
sirius-disease-furry-phrase-5 = Let's be friends, >w<!
admin-smite-sirius-furry-virus-description = Infects the target with the furry virus.
sirius-disease-infection-symptom = The wound throbs and oozes pus.
sirius-disease-cirrhosis-symptom = Your liver aches and your head swims.

sirius-disease-contracted = You caught: { $disease }
sirius-disease-cured = You recovered from: { $disease }
# #Sirius Change: names are no longer shown on examine; this key is kept for old clients.
sirius-disease-examine = [color=#a82424]Sick:[/color] { $diseases }

# #Sirius Add: virus stages and health analyzer output.
sirius-virus-stage-incubation = incubation
sirius-virus-stage-mild = mild
sirius-virus-stage-severe = severe
sirius-virus-analyzer-line = [color=#a82424]Virus:[/color] { $disease } — { $stage }, ticks { $ticks }/{ $death }

# #Sirius Change: full analyzer report for every disease category.
sirius-disease-category-disease = disease
sirius-disease-category-virus = virus
sirius-disease-category-infection = infection
sirius-disease-category-organ = organ disease
sirius-disease-stage-generic = stage { $stage } of { $total }
sirius-disease-progress-virus = ticks { $ticks }/{ $death }
sirius-disease-progress-time = { $seconds } s
sirius-disease-analyzer-line = [color=#a82424]{ $category }:[/color] { $disease } — { $stage }; { $progress }. { $description } Treatment: { $cures }
sirius-disease-analyzer-no-cure = no known treatment
sirius-cure-time = recovers after { $seconds } s
sirius-cure-time-random = recovers after { $min }–{ $max } s
sirius-cure-reagent = reagent { $reagent } ({ $amount }+)
sirius-cure-home = bed rest, fluids and food
sirius-cure-low-blood = blood below { $fraction }
sirius-cure-no-radiation = radiation cleared
sirius-cure-washed = washed with soap (cleanliness { $cleanliness }+)
sirius-cure-ointment = ointment
sirius-cure-shower = plain shower
sirius-cure-unknown = unknown

alerts-sirius-disease-name = Disease
alerts-sirius-disease-desc = The character has an active disease.
alerts-sirius-vaccination-name = Vaccination
alerts-sirius-vaccination-desc = Immunity is developing. Infection during this time will spoil the vaccination.

# #Sirius Add: blood sample, analyzer and five-dose vaccinator chain.
sirius-disease-blood-sample-name = blood sample
sirius-disease-blood-sample-desc = A single-use sample taken from an infected character.
sirius-disease-vaccine-name = vaccine
sirius-disease-vaccine-desc = A syringe that grants full immunity to one virus.
sirius-disease-vaccinator-name = vaccinator
sirius-disease-vaccinator-desc = Turns an analyzed blood sample into five vaccine doses.

sirius-disease-sample-used = The sample was already used.
sirius-disease-sample-no-virus = This character has no virus.
sirius-disease-sample-collecting = Drawing blood...
sirius-disease-sample-collected = Blood sample collected.
sirius-disease-analysis-no-sample = An infected blood sample is required.
sirius-disease-analysis-already = The sample was already analyzed.
sirius-disease-analysis-started = Analyzing the sample...
sirius-disease-analysis-finished = The sample has been analyzed.
sirius-disease-vaccinator-no-sample = An analyzed blood sample is required.
sirius-disease-vaccinator-busy = The vaccinator is already running.
sirius-disease-vaccinator-started = Preparing five vaccine doses...
sirius-disease-vaccinator-finished = The vaccine is ready — five doses.
sirius-disease-vaccine-named = { $disease } vaccine
sirius-disease-vaccine-empty = The vaccine is already empty.
sirius-disease-vaccine-injected = Vaccine injected.

# #Sirius Add: prophylactic vaccinations take five minutes and fail if the virus is already active.
sirius-disease-vaccination-influenza-name = influenza vaccination
sirius-disease-vaccination-influenza-desc = Builds immunity to influenza unless infection occurs again during the next five minutes.
sirius-disease-vaccination-rabies-name = rabies vaccination
sirius-disease-vaccination-rabies-desc = Builds immunity to rabies unless infection occurs again during the next five minutes.
sirius-disease-vaccination-chickenpox-name = chickenpox vaccination
sirius-disease-vaccination-chickenpox-desc = Builds immunity to chickenpox unless infection occurs again during the next five minutes.
sirius-disease-vaccination-evolution-name = evolution virus vaccination
sirius-disease-vaccination-evolution-desc = Builds immunity to the evolution virus unless infection occurs again during the next five minutes.
sirius-disease-vaccination-empty = The vaccination is already used.
sirius-disease-vaccination-injected = Vaccination given. Immunity will develop later.
sirius-disease-vaccination-refused = The vaccination will not work: the character is already infected or immune.
sirius-disease-vaccination-started = Immunity to { $disease } is developing...
sirius-disease-vaccination-ready = Immunity to { $disease } has developed.
sirius-disease-vaccination-lost = The vaccination failed: the virus is already in the body.

# #Sirius Add: per-limb wound infection.
sirius-wound-itch = Your { $part } itches.
sirius-wound-examine = [color=#a82424]Infection (level { $level }):[/color] { $parts }
sirius-wound-immune = Your { $part } developed immunity to infection.
sirius-wound-cured = The infection has completely subsided.
sirius-wound-analyzer-line = [color=#a82424]Infection:[/color] { $part } — stage { $stage }, ticks { $ticks }/100, immunity { $immunity }/100 ({ $status }), treatment: { $treatment }
sirius-wound-active-status = active
sirius-wound-immune-status = immune
sirius-wound-treatment-none = none
sirius-wound-treatment-partial = partial
sirius-wound-treatment-full = full

# #Sirius Add: organ infections — analyzer-only, drug-gated immunity.
sirius-organ-itch = Your { $organ } aches.
sirius-organ-immune = Your { $organ } developed immunity to infection.
sirius-organ-cured = The organ infection has completely subsided.
sirius-organ-analyzer-line = [color=#a82424]Organ infection:[/color] { $organ } in { $part } — stage { $stage }, ticks { $ticks }/100, immunity { $immunity }/100 ({ $status }), treatment: { $treatment }

# #Sirius Change: expanded disease roster descriptions avoid raw stats.
sirius-disease-radiation-name = Radiation sickness
sirius-disease-radiation-desc = Weakness and exhaustion until the radiation is cleared from the body.
sirius-disease-brain-name = Brain disease
sirius-disease-brain-desc = An organ disease that affects the mind. Carried by bites from infected insects.
sirius-disease-dysentery-name = Dysentery
sirius-disease-dysentery-desc = Causes dehydration. Caught from raw food, rotten meat or contaminated water.
sirius-disease-concussion-name = Concussion
sirius-disease-concussion-desc = A brief loss of coordination after an injury.
sirius-disease-ulcers-name = Weeping ulcers
sirius-disease-ulcers-desc = Every wound starts bleeding and heals poorly.
sirius-disease-heat-name = Heat flashes
sirius-disease-heat-desc = Sudden waves of heat drain your strength.
sirius-disease-lungs-name = Slime in the lungs
sirius-disease-lungs-desc = An organ disease that makes breathing and moving difficult.
sirius-disease-tremors-name = Tremors
sirius-disease-tremors-desc = Shaking hands make accurate shooting difficult.
sirius-disease-radworms-name = Rad-worms
sirius-disease-radworms-desc = Parasites make radiation hurt worse.
sirius-disease-plague-name = Plague
sirius-disease-plague-desc = A severe illness that weakens every ability.
sirius-disease-swampgas-name = Swamp gases
sirius-disease-swampgas-desc = Swamp fumes make communication difficult. It passes with time.
sirius-disease-itch-name = Swamp itch
sirius-disease-itch-desc = An unbearable itch makes movement difficult. Spread by mattresses lying on bare ground.
sirius-disease-joint-name = Joint lock
sirius-disease-joint-desc = An aching joint slows hand-to-hand combat.
sirius-disease-nogohlop-name = Nogohlop
sirius-disease-nogohlop-desc = An illness that saps muscle strength.
sirius-disease-jelly-name = Jelly finger
sirius-disease-jelly-desc = Fingers refuse to obey; every action takes longer.
sirius-disease-ears-name = Ear congestion
sirius-disease-ears-desc = Muffled hearing makes orientation difficult.
sirius-disease-iglespin-name = Iglespin
sirius-disease-iglespin-desc = Aching bones slow your step.
sirius-disease-boneworms-name = Bone worms
sirius-disease-boneworms-desc = Parasites make bones brittle.
sirius-disease-bloodworms-name = Blood worms
sirius-disease-bloodworms-desc = Parasites in the blood make every wound hurt more.
sirius-disease-fever-name = Fever
sirius-disease-fever-desc = High fever throws off melee accuracy.
sirius-disease-parasites-name = Parasites
sirius-disease-parasites-desc = You feel hungry all the time.
sirius-disease-pustules-name = Glowing pustules
sirius-disease-pustules-desc = Wounds wash radiation out of the body.
sirius-disease-upies-name = Upsies
sirius-disease-upies-desc = Misfortune follows you everywhere.

# #Sirius Add: disease protection line in the armor examine details.
sirius-armor-examine-disease = - [color=green]Disease protection[/color]: [color=lightblue]{ $value }%[/color].
