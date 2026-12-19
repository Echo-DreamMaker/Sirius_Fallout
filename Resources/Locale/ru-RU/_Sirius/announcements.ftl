announcement-time-hours = { $count ->
    [one] { $number } час
    [few] { $number } часа
    [many] { $number } часов
   *[other] { $number } часов
}
announcement-time-minutes = { $count ->
    [one] { $number } минута
    [few] { $number } минуты
    [many] { $number } минут
   *[other] { $number } минут
}
announcement-time-seconds = { $count ->
    [one] { $number } секунда
    [few] { $number } секунды
    [many] { $number } секунд
   *[other] { $number } секунд
}
announcement-time-two-parts = { $first } и { $second }
announcement-time-three-parts = { $first }, { $second } и { $third }

announcement-time-number-zero = ноль
announcement-time-number-one = один
announcement-time-number-two = два
announcement-time-number-three = три
announcement-time-number-four = четыре
announcement-time-number-five = пять
announcement-time-number-six = шесть
announcement-time-number-seven = семь
announcement-time-number-eight = восемь
announcement-time-number-nine = девять
announcement-time-number-ten = десять
announcement-time-number-eleven = одиннадцать
announcement-time-number-twelve = двенадцать
announcement-time-number-thirteen = тринадцать
announcement-time-number-fourteen = четырнадцать
announcement-time-number-fifteen = пятнадцать
announcement-time-number-sixteen = шестнадцать
announcement-time-number-seventeen = семнадцать
announcement-time-number-eighteen = восемнадцать
announcement-time-number-nineteen = девятнадцать

# #Sirius Add: женские формы числительных для минут/секунд ("две минуты", "одна секунда").
announcement-time-number-feminine-one = одна
announcement-time-number-feminine-one-accusative = одну
announcement-time-number-feminine-two = две

announcement-time-tens-twenty = двадцать
announcement-time-tens-thirty = тридцать
announcement-time-tens-forty = сорок
announcement-time-tens-fifty = пятьдесят
announcement-time-tens-sixty = шестьдесят
announcement-time-tens-seventy = семьдесят
announcement-time-tens-eighty = восемьдесят
announcement-time-tens-ninety = девяносто

announcement-time-tens-ones = { $tens } { $ones }

# #Sirius Add: готовые названия сотен.
announcement-time-hundreds-1 = сто
announcement-time-hundreds-2 = двести
announcement-time-hundreds-3 = триста
announcement-time-hundreds-4 = четыреста
announcement-time-hundreds-5 = пятьсот
announcement-time-hundreds-6 = шестьсот
announcement-time-hundreds-7 = семьсот
announcement-time-hundreds-8 = восемьсот
announcement-time-hundreds-9 = девятьсот

announcement-time-hundreds = { $hundreds }{ $rest }

# #Sirius Add: тысячи согласуются по роду (женский) и числу.
announcement-time-thousands = { $count ->
    [one] { $thousands } тысяча{ $rest }
    [few] { $thousands } тысячи{ $rest }
    [many] { $thousands } тысяч{ $rest }
   *[other] { $thousands } тысяч{ $rest }
}
