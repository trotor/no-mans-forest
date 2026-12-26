# Vaihe 2: ohjattu ensimmäinen taistelu ja puuttuvat äänet (26.12.2026)

Pohjana `2026-12-25-touch-ui-tips-design.md` §9. Käyttäjä: "tee ja jatka sen jälkeen".

## 1. Tavoite

Uusi pelaaja voittaa ensimmäisen taistelunsa noin viidessä minuutissa ja on silloin itse valinnut ryhmän, liikkunut, tulittanut,
hiipinyt ja hyökännyt. Iskuosastossa suoraan juokseva joukkue voi tuhoutua kahdessa minuutissa. Täällä suoraan tavallisella
käskyllä (Etene) kulkeva joukkue ei saa tuhoutua.

## 2. Tehtävä `ensitaistelu`

- Karhumäen kartan eteläinen aukio. Seitsemän omaa, kaksi kokematonta vihollista mökin luona (kolmella 20 taistelusta
  meni pieleen kolme, kahdella ei yksikään). Tavoite: tutki vihollisen johtaja.
- Aina samanlainen: ei `variation`, ei partioita, ei vastahyökkäystä eikä tutkimaan lähtijöitä. Jokaisella miehellä on paikka.
- `order: 0`, joten "Pelaa" avaa sen ensimmäisenä. Ei kuulu kampanjaan `jatkosota`. Voi pelata uudestaan listasta.

## 3. Neuvot (`lessons:` tehtävän tiedostossa)

- Yksi neuvo kerrallaan. Neuvossa on teksti kosketukselle (`touch`) ja hiirelle (`mouse`), ehto (`done`) ja halutessa paikka
  (`at`), johon nuoli osoittaa tavoitteen sijasta.
- Vaihe päätellään joka kerta pelin tilasta (`Lessons.Current`), sitä ei tallenneta. Jatkettu tallennus on siis oikeassa kohdassa,
  eikä simulaatioon tule mitään.
- Ehdot:

| Ehto | Täyttyy, kun | Laji |
|---|---|---|
| `selected: ryhmä` | ryhmä on valittuna | hetkellinen |
| `contact: true` | vihollinen on nähty | hetkellinen |
| `reached: paikka`, `squad` | ryhmän mies on 15 metrin päässä | hetkellinen |
| `objective: tavoite` | tavoite on saavutettu; viimeinen neuvo pysyy siis loppuun asti | hetkellinen |
| `ordered: move / fire / attack`, `squad` | käsky on annettu, millä tavalla tahansa | pysyvä |

- Viimeinen täyttynyt pysyvä ehto kuittaa kaikki sitä edeltävät. Siitä eteenpäin kuitataan hetkelliset ehdot niin pitkälle kuin
  ne täyttyvät. Omin päin pelaava ei siis jää jumiin neuvoon.
- Hyökkäyskäsky on käsky kaikille, jotka ovat suunnitelmassa. Kun kaikki tiedossa olevat viholliset on nähty kaatuneina,
  tuli- ja hyökkäysneuvo on täytetty: neuvo ei koskaan pyydä mahdotonta.
- Neuvo vihollisesta tulee vasta, kun vihollinen on nähty: ampumisneuvoa edeltää aina `contact`.
- "Ohita neuvot" piilottaa neuvot siltä pelikerralta.

## 4. Näkymät

- Kosketus ja hiiri: neuvo paperilla tavoitteen alla, vieressä Ohita. Ryhmän valintaneuvossa kortin reuna hehkuu (kosketus).

## 5. Äänet

- Äänettömät 20 ääntä syntetisoidaan (`tools/audio/foley.py`), CC0. Mitään ei ladata.
- Metsän taustaääni: tuuli ja harvat linnut, soi hiljaa silmukkana taistelun ajan. Ympäristön säädin on jo asetuksissa.
- Puheen ja musiikin säätimet näkyvät vasta, kun niille on ääniä.

## 6. Valmis, kun

- Testi pelaa opetetut käskyt usealla siemenellä ja voittaa. Toinen testi etenee suoraan kohti vihollista (Etene): enintään
  kolme miestä menettää toimintakykynsä. Sama Juokse-käskyllä: joukkue ei tuhoudu.
- `tools/test.sh` ja `tools/aot-check` menevät läpi, ja neuvoista on kuva kosketus- ja hiirinäkymästä.

## 7. Juoksija hakeutuu suojaan (käyttäjä 26.12.2026: "suosituksen mukaan")

Juoksevat miehet eivät ammu. Koeversiossa 4 kaksoisnapautus juoksi oletuksena, ja suoraan juossut joukkue tuhoutui vastaamatta tuleen.

- Kun juoksukäskyllä liikkuvaan osutaan tai häntä ammutaan läheltä ohi, hän keskeyttää juoksun ja hakeutuu suojaan tai maahan kuten
  `2026-09-25-take-cover-design.md` §4. Tämä koskee myös kovia miehiä. Suojasta hän ampuu.
- Reaktio tulee kerran tulituksen alkaessa. **Uusi juoksukäsky tulen alla menee läpi**: aukon yli pääsee, kun sitä todella tarkoittaa.
- Ennallaan: rynnäkkö, hyökkäyssuunnitelma, suojaan juokseva, haavoittuneen kantaja ja puhelimelle juokseva vihollinen.
- Sääntö on sama viholliselle.
