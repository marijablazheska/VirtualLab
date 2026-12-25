# Obrazlozenie za proektot: Virtuelna laboratorija

## 1. Kratok opis

Aplikacijata e izrabotena vo Unity kako 3D virtuelna laboratorija za eksperimenti so supstancii. Korisnikot moze da izbere supstancija od polica, da ja izmeri na vaga, a pritoa da dobie soveti za potrebna kolicina za ponudena hemiska reakcija, da podgotvi primerok vo epruveta, da go dodade vo casa za mesanje, da izvrsi mesanje i da go zagree rastvorot vo kolba so plamenik.

Aplikacijata e prilagodena za Meta Quest 3 VR headset, so poddrska za sledenje na dvizenjeto na glavata i interakcija so dvata kontroleri. Dopolnitelno ima PC nacin za testiranje so gluvce i tastatura, kako i mobilen 3D Box VR rezim.

## 2. Koristena tehnologija i konfiguracija

- Engine: Unity
- Verzija na Unity Editor: 6000.3.17f1
- Jazik: C#
- Operativen sistem: Android
- VR tehnologija: OpenXR
- Glavna scena: Assets/Scenes/VirtualLab.unity
- Glavna skripta: Assets/Scripts/VirtualLabBootstrap.cs
- Target platforma: mobilen ured so 3D Box/Cardboard VR preglednik, Meta Quest 3
- Dopolnitelno: PC test mode so gluvce/tastatura
- Interakcija: Unity Input System, Raycasting i Drag & Drop
- Kontroleri: Meta Quest Touch Plus
- AI integracija: Google Gemini API (API key izostaven od GitHub)
- Dopolnitelna skripta: Assets/Scripts/Llmreactionservice.cs
- Sopstven shader: Assets/Resources/LabGlass.shader
- Graficki efekti: 3D geometrija, transparentni materijali i Particle System
- Zvucni efekti: programski generirani zvuci

Laboratoriskata sredina, opremata i interaktivnite elementi se generiraat programski preku C# skripti, so koristenje na Unity primitivni objekti, proceduralno generirana 3D geometrija, sopstveni materijali i shaderi.

## 3. Laboratoriski objekti i nivna uloga

- Vaga: 	Digitalna vaga za merenje i prilagoduvanje na kolicinata na supstanciite, so memoriranje na izmerenite vrednosti i oznaki vo boja.
- Epruveta: 	Sad za primanje, merenje i prenesuvanje na izbranata supstancija vo casa.
- Casa: 	Glaven sad za sobiranje na povekje supstancii, prikaz na nivnite boi i mesanje.
- Masina za mesanje (shaker): 	Ured postaven pod casata koj ovozmozuva avtomatsko mesanje preku aktiviranje na kruzno kopce.
- Kolba: 	Staklen sad postaven na drzach nad plamenikot, namenet za zagrevanje na rastvori.
- Plamenik: 	Ured za zagrevanje so kopce za vklucuvanje i isklucuvanje i digitalen prikaz na temperaturata.
- Polica so supstancii: 	Sodrzi 4 sadovi so razlicni supstancii: kiselina, baza, bakar sulfat i karbonat.
- Informativna tabla: 		Prikazuva instrukcii, soveti, rezultati, produkti od reakciite i sledni mozni cekori.
- Zvucna ikona:		Ovozmozuva vklucuvanje i isklucuvanje na zvucnite efekti.
- Reset ikona:		Ja vraka laboratorijata vo pocetna sostojba za nov eksperiment.

## 4. Logika na interakcii

Interakcijata so laboratoriskite objekti se realizira preku VR kontroleri so koristeње na Raycasting i Drag & Drop mehanizam.

Osnovniot tek na rabota e:
1. Korisnikot izbira supstancija od policata i ja prenesuva do epruvetata.
2. Napolnetata epruveta se prenesuva do digitalnata vaga.
3. Korisnikot ja prilagoduva kolicinata so kopcinjata + i −.
4. Izmereniot primerok se prenesuva vo casata so preturanje.
5. Postapkata moze da se povtori so druga supstancija.
6. Korisnikot moze da ja aktivira masinata za mesanje ili direktno da ja prenese sodrzinata vo kolbata.
7. Zagrevanjeto se aktivira preku kopceto na plamenikot.
8. Rezultatite i produktite od reakcijata se prikazuvaat na informativnata tabla.
9. So aktiviranje na reset ikonata se zapocnuva nov eksperiment.

## 5. Eksperimenti

### Kiselina + Baza

Rezultat: neutralizacija. Rastvorot menuva boja vo svetlo zelena i se slusa zvucen efekt.

### Kiselina + Karbonat

Rezultat: osloboduvanje gas. Se pojavuvaat meurcinja/cad i se slusa reakcija.

### Bakar sulfat + Baza

Rezultat: formiranje sin talog. Rastvorot dobiva posilna sina boja i se slusa zvucen efekt.


## 6. Kratko upatstvo za rabota

Primer za Kiselina + Karbonat reakcija:

1. Zemi go sadot so Kiselina od policata.
2. Povleci go do epruvetata.
3. Prenesi ja epruvetata na vagata.
4. Prilagodi ja kolicinata spored prikazanata cel.
5. Preturi ja sodrzinata vo casata.
6. Povtori ja postapkata so Karbonat.
7. Aktiviraj ja masinata za mesanje.
8. Nabljuduvaj gi vizuelnite i zvucnite efekti.
9. Procitaj go objasnuvanjeto za reakcijata i nejzinite produkti na informativnata tabla.
10. Aktiviraj ja reset ikonata za nov eksperiment.

Primer za Bakar sulfat + Baza so dopolnitelno zagrevanje

1. Zemi go sadot so Bakar sulfat od policata.
2. Povleci go do epruvetata.
3. Prenesi ja epruvetata na digitalnata vaga.
4. Prilagodi ja kolicinata spored prikazanata cel.
5. Preturi ja sodrzinata vo casata.
6. Povtori ja postapkata so Baza.
7. Aktiviraj ja masinata za mesanje preku kruznoto kopce. (opcionalno)
8. Nabljuduvaj go formiranjeto na sin talog od bakar(II) hidroksid.
9. Procitaj go objasnuvanjeto za reakcijata i nejzinite produkti na informativnata tabla.
10. Prenesi ja sodrzinata od casata vo kolbata postavena nad plamenikot.
11. Vkluci go plamenikot preku crvenoto kopce.
12. Sledi go zgolemuvanjeto na temperaturata na digitalniot ekran i nabljuduvaj gi vizuelnite efekti pri zagrevanjeto.
13. Po zavrsuvanjeto na zagrevanjeto, procitaj go objasnuvanjeto za termickoto razlozuvanje na bakar(II) hidroksid na bakar(II) oksid i voda.
14. Iskluci go plamenikot i aktiviraj ja reset ikonata za zapocnuvanje nov eksperiment.


## 7. Vizuelni i zvucni efekti

Aplikacijata prikazuva:

- promena na boja na tecnosta
- tecnost vo epruveta po merenje
- tecnost vo casa po dodavanje
- tecnost vo kolba pri zagrevanje
- plamen na plamenikot
- cad i meurcinja kaj reakcija so gas
- rezultat/observacija na panelot
- programski generiran zvuk pri izbor, merenje, dodavanje, mesanje i reakcija
- transparentni 3D stakleni sadovi
- volumetriski prikaz na tecnostite i sloevitost
- animirano dvizenje na sadovi, aparatura i preturanje na tecnosti
- moznost za isklucuvanje na zvukot
- celosno modelirana 3D laboratorija


## 8. VR nacin

Aplikacijata e optimizirana za Meta Quest 3 preku OpenXR tehnologijata, koja ovozmozuva stereoskopski prikaz i interakcija so virtuelnata sredina.

VR funkcionalnostite vklucuvaat:
- Sledenje na pozicijata i orientacijata na glavata (6DoF).
- Poddrska za lev i desen VR kontroler.
- Vizuelen pokazuvac za selekcija na objekti.
- Interakcija preku trigger kopceto.
- Zemanje, prenesuvanje i spustanje na objekti.
- Vizuelna povratna informacija pri pravilno pozicioniranje.
- Prilagodena pozicija na korisnikot za podobra preglednost na laboratoriskata masa.
Dopolnitelno se poddrzuvaat PC rezim i mobilen Cardboard VR rezim so interakcija preku pogled.


## 9. Sistem za merenje i soveti

Digitalnata vaga ovozmozuva merenje i prilagoduvanje na kolicinata na sekoja supstancija vo cekori od 0,1 g.

Sistemot gi memorira kolicinite na upotrebenite supstancii i gi prikazuva preku numericki vrednosti i oboeni indikatori.

Korisnikot dobiva vizuelna povratna informacija za preciznosta na merenjeto:
- Zelena boja – postignata cel.
- Zolta boja – vrednost bliska do celta.
- Crvena boja – pogolemo odstapuvanje od celta.
Informativnata tabla dava soveti za potrebnite kolicini, rezultatite od eksperimentot i moznostite za prodolzuvanje so zagrevanje ili zapocnuvanje nova reakcija.


## 10. Integracija na AI
Aplikacijata koristi Google Gemini API za dopolnitelna obrabotka na hemiski reakcii koi ne se direktno definirani vo programskata logika.

Sistemot gi isprakja iminjata i kolicinite na izbranite supstancii i dobiva strukturiran odgovor vo JSON format koj sodrzi:
- opis na reakcijata
- boja na rastvorot
- pojava na gas
- pojava i boja na talog
- promena na temperaturata
- soodveten zvucen efekt
Dobienite podatoci se koristat za generiranje na soodvetni vizuelni i zvucni efekti vo virtuelnata laboratorija.

Sistemot poddrzuva memoriranje na prethodno dobieni odgovori, povtorni obidi i koristenje na alternativen AI model pri privremena nedostapnost na glavniot model.

Osnovnite prethodno definirani reakcii funkcioniraat nezavisno od internet konekcijata.



## 11. Referenci i koristeni resursi

- Unity Manual / Unity Documentation za osnoven 3D workflow, GameObjects, Materials, Cameras, AudioSource i ParticleSystem.
- Unity C# API za runtime kreiranje objekti i interakcija so OnMouseDown/Raycast.
- Osnovni hemiski koncepti za neutralizacija, reakcija na kiselina so karbonat i talozenje so bakar sulfat i baza.
- Unity 6.3 Documentation
- Unity Input System
- Unity OpenXR Plugin
- Meta Quest Developer Documentation
- Google Gemini API Documentation
- Unity ShaderLab and HLSL
- Unity Particle System


Ne se koristeni gotovi 3D modeli, teksturi ili nadvoresni asset paketi.
