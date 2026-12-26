# Yllätykset matkalla (26.12.2026)

Käyttäjä: "Voisiko tuossa matkalla olla joku etukäteen pudotettu kätkö tai vähän vaihtelevaa maastoa/randomia että olisi vaikeampi tylsistyä?
Eli siis monipuolisemmat tehtävät?" Tarkemmat valinnat ovat omia.

Kaikki arvotaan tehtävän `variation:`-osiossa ennen alkua (`MissionVariation.Roll`): sama siemen antaa saman pelin, joten tallennus, päivän
taistelu ja kaverihaaste toimivat ennallaan. Ohjattu ensimmäinen taistelu pysyy aina samana.

## 1. Yllätykset (`surprises`)

`pick: [min, max]` kertoo, montako yllätystä listalta (`of`) tulee tähän peliin. Yllätyksellä on paikat (`spots`), joista yksi arvotaan; sen miehet,
esineet ja kätkö siirtyvät mukana. `message` kerrotaan heti alussa, jos siitä kuuluu tietää.

- **Kätkö (`cache`)**: jokainen oma mies, joka tulee 8 metrin päähän, saa kerran lippaita ja käsikranaatteja sen verran kuin jaksaa kantaa.
  `shells` lisää kranaatinheittimen ammuksia. `marks` on vihollisen luonnos: ryhmän paikat merkitään viimeksi tunnettuina.
- Kätkön summittainen alue on kartalla, ellei se ole `hidden`. Tarkka paikka selviää vasta silmin. Avaamattoman kätkön vieressä on laukun merkki.
- **Vihollisia** (`men`), esimerkiksi kaksi harhautunutta nuotiolla. Heistä ei varoiteta.

## 2. Maasto (`ground`)

Tuulenkaatoja, kivikoita ja kranaattikuoppia arvotaan tehtävän alueelle: suojaa eri paikoissa joka kerta. Ei teille, veteen, miesten lähtöpaikoille,
poteroihin eikä muiden esineiden päälle. Ne ovat maastoa, joten ne näkyvät alusta asti.

## 3. Sumu (`fog: <prosentti>`)

Joskus on sumua: kaikki havaitsevat toisensa hitaammin (60 % valosta), viholliset samoin. Siitä kerrotaan alussa.

## 4. Leirin aukio

Leirin ympäriltä kaadettu metsä paljasti leirin paikan, vaikka teltat piirrettiin vasta silmin nähtyinä. Nyt maa, puut ja kartat piirretään
pelaajan kartasta (`GameSession.PlayerMap`): aukio on metsää, kunnes joku omista näkee esineen. Säännöt käyttävät simulaation omaa karttaa.
Mökit, aidat ja muut kartalla alusta asti olevat (`Known`) näkyvät aukioineen heti.
