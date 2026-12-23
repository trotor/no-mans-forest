# Grafiikka: elävämpi metsä

Käyttäjä 24.12.2026: "Paranna peliä ja grafiikoita." Päätökset tein itse kuvakaappausten perusteella.

## Mitä oli vialla

Maassa näkyi 4 metrin laattaruudukko, maastojen rajat olivat kovia, vesi ja lumi seisoivat, puut eivät liikkuneet, ja
räjähdykset ja osumat olivat pelkkiä ympyröitä, jotka katosivat puolessa sekunnissa.

## Päätökset

1. **Maa** (`ground.gdshader`): kuvio siirtyy laikuittain, joten ruudukko ei toistu; rajat limittyvät pikseleinä;
   rannassa on märkä reuna; vesi väreilee; lumessa on tuulen uria ja kimallusta.
2. **Puut**: latvat huojuvat hiukan (enintään 3 pikseliä, alle 10 cm). Kivet, varjot ja miehet pysyvät paikoillaan.
3. **Taistelu**: suuliekki on liekin muotoinen ja valaisee ympäristöään, osuma pöllyttää maata, räjähdys heittää
   multaa ja jättää savun, joka ajelehtii tuulessa ja haihtuu. Savu elää peliajassa: tauolla se seisoo.
   Näkymättömän ampujan savua **ei** näytetä, sillä se paljastaisi hänet.
4. **Sää**: talvella hiljainen lumisade, kesäaamuna (klo 2–7) ohut sumu. Pelkkää ulkoasua: näkyvyys simulaatiossa ei
   muutu, joten sumu on niin ohut, että miehet erottuvat.
5. **Asetus** "Sää ja tuuli" (oletuksena päällä) poistaa sään ja huojunnan, jos liike häiritsee tai kone on hidas.

## Testit

Savu: räjähdyksestä ja näkyvästä ampujasta, ei näkymättömästä; pysähtyy tauolla; haihtuu; määrä on rajattu. Sää kellon
ja talven mukaan. Asetus säilyy tiedostossa. Ulkoasu kuvakaappauksista samoista paikoista ennen ja jälkeen, ja
ruudunpäivitys mitataan.
