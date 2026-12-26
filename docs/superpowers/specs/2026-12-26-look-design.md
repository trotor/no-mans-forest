# Ulkoasu, esineet ja tahti (26.12.2026)

Käyttäjän palaute koeversiosta 3: peli on pelattava, mutta grafiikka ja napit ovat ankeita, kartalla on liian vähän
nähtävää, tehtävä on hidas, valikko aukeaa aina ja miehet pujottelevat.

## 1. Periaate

Aloitussivun ilme koko peliin: matala ilta-aurinko luoteesta, tumma kuusikko, messinki ja karttapaperi.

## 2. Taistelukentän kuvat

- `tools/art/solid.py` mallintaa kaiken kolmiulotteisena ja valaisee sen samasta suunnasta: puut, kivet, miehet, esineet.
- Tarkkuudet: puut ja maasto 64, miehet 48, esineet 40 kuvapistettä metrille. `objects.json` ja `props.json` kertovat
  mitan (`pixelsPerMetre`), ja peli piirtää oikeaan kokoon.
- Kuvista tehdään pienennökset (mipmap), jottei kaukaa katsottu kuva välky.
- Kaukaa katsottuna miehet piirretään enintään 1,8-kertaisina, jotta he erottuvat puhelimella.
- Kasvot (8 kummallekin puolelle) ovat SVG-piirroksia, jotka Chrome piirtää. Testit eivät tarvitse Chromea.

## 3. Käyttöliittymä

- `Look.cs`: maalattu teräslevy (painettavat), messinki (valittu ja suositeltu), paperi (luettavat). Piirretään
  vektoreina, joten jälki on terävä joka näytöllä.
- `Glyphs.cs`: jokaisella käskyllä oma merkki.
- Ryhmäkortissa on miesten kasvot; viiva alla kertoo kunnon (vihreä, keltainen, yliviivattu).

## 4. Esineet kartalla

- Tehtävän `props:` tuntee 12 uutta esinettä. `PropGround.Kinds` kertoo koon, suojan, peiton ja hidastuksen, ja
  `PropGround.Lay` tekee niistä kartan kopioon aukon ja suojan. Mikään ei ole läpipääsemätön, joten kukaan ei jää jumiin.
- Mökki, aita ja heinäsuova näkyvät kartalla alusta asti, muut vasta kun omat ovat nähneet ne.
- Puute: esineen raivaama aukko näkyy maastossa ja paperikartalla jo ennen kuin esine on nähty.

> 26.12.2026: §5:n kaksoisnapautus ja muistettu liikkumistapa on poistettu, ks. `2026-12-26-touch-modes-design.md`.

## 5. Kaksoisnapautus

- Yksi napautus näyttää merkin ja oletuskäskyn (`2× Etene`). Jos toista ei tule 0,28 sekunnissa, napit aukeavat.
- Toinen napautus antaa käskyn heti ilman valikkoa ja taukoa.
- Maastossa oletus on se liikkumistapa, jota viimeksi käytettiin, aluksi eteneminen (`WayToMove`). Juoksevat miehet
  eivät ammu eivätkä pysähdy, joten kun vihollinen on tiedossa, kaksoisnapautus ei koskaan juokse (muutettu 26.12.2026: koeversiossa 4
  oletus oli juoksu, ja suoraan juossut joukkue tuhoutui).

## 6. Suorat reitit

- Haku kulkee edelleen metrin neliöruuduissa, mutta mies kävelee suoraan reitin kaukaisimpaan pisteeseen, johon linja on
  auki eikä yli 12 % hitaampi (`Pathfinder.BuildWaypoints`). Vihollisen valvomaa maata ei oikaista.

## 7. Tahti

- Iskuosasto: lähtö 70 metrin päässä mökin tiesulusta, leiri kumpareen takana, ja käskyjen löydyttyä takaa-ajajat.
  Vihollisia 15 (ennen 9), kranaatinheittimellä 12 laukausta (ennen 8).
- Hylky: lähtö 355 metrin päässä hylystä (ennen 565), huoltopaikka matkalla, etsintäpartio liikkeelle 30–110 sekunnissa.
- Mitattu 6 siemenellä: ensimmäinen kosketus Hylyssä 1.42 (ennen 6.20), kesto 9 min (ennen 15), pelastus 5/6 (ennen 6/8).
  Vartiopaikka on suoralla reitillä, joten vihollinen hälytetään lähes aina noin 2 minuutissa. Hiljaa pääsee vain kiertämällä.
- Iskuosasto, 6 siementä hyökkäyskäskyllä: omia pois 1,2/7, vihollisia 3,3, johtaja kaatui 1/6 kerrasta. Lukuja ei voi verrata
  vanhaan (5,5/7), koska vihollisten määrä ja lähtöpaikka ovat muuttuneet. Käskyjen ottamista ja paluuta takaa-ajossa ei ole mitattu.
- Iskuosasto, 8 siementä, koko joukkue suoraan kumpareelle: juosten omia pois 5,1/7 viidessä minuutissa, ja kahdessa
  pelissä kaikki kaatuivat noin 100–125 sekunnissa. Etenemällä 4,5/7 eikä yhtään tuhoutunut. Tiesulku täytyy siis raivata ensin.
