import re,sys
sys.path.insert(0,'../herramientas')
from comun import buscar_igual
from pathlib import Path
R=[(r'Este esquema','Este plan'),(r'\ble enseñará cómo\b','te enseñará a'),(r'\bte enseñará cómo\b','te enseñará a'),(r'^Ubique la lejía en el baño y recójala','Ubica la lejía en el baño y recógela'),
(r'para soltar el cubo','para soltar el balde'),(r'para dejar caer el cubo','para soltar el balde'),(r'^Pulsa la tecla','Presiona la tecla'),(r'¿Sabes de quién estoy enamorado\?','¿Sabes de quién estoy enamorada?'),
(r'^¡Recuperé una revista!','¡Recuperaste una revista!'),(r'^Bienvenido, estimado cliente\.','Bienvenida, estimada clienta.'),(r'Por favor, tómate tu tiempo\.','Por favor, tómese su tiempo.'),
(r'estimado cliente','estimada clienta'),(r'querido cliente\. No tienes','querida clienta. No tiene'),(r'^¡Muchas gracias por tu compra!','¡Muchas gracias por su compra!'),
(r'^¡Disfruta de tu comida\.\.\. y del sueño que tendrás','¡Disfrute de su comida... y del sueño que tendrá'),(r'"Matchmaking"','"Emparejamiento"'),(r'^Le permite grabar','Te permite grabar'),
(r'^Auriculares y auricular$','Auriculares y audífono'),(r'^Origen Ramen$','Ramen del Origen'),(r'^Ramen forastero$','Ramen Forastero'),(r'^Ramen Ancestro$','Ramen Ancestral'),
(r'^Madre ramen$','Ramen Madre'),(r'^Ramen de verdad$','Ramen de la Verdad'),(r'^¡Bienvenidos a Dream Ramen!','¡Bienvenida a Dream Ramen!'),
(r'^Rechazar la comida de sabotaje de Amai \(miércoles\)','Rechazo de Amai (miércoles): Sabotear la comida'),(r'^Expulsar a Amai - Informar sobre tareas de limpieza desatendidas','Expulsar a Amai: Denunciar que no hizo la limpieza'),
(r'^Expulsar a Amai - Denunciar peligro para la salud','Expulsar a Amai: Denunciar riesgo para la salud'),(r'^Expulsar a Amai - Denunciar malversación de fondos','Expulsar a Amai: Denunciar malversación de fondos'),
(r'por asesinato\.$','en un asesinato.'),(r'^No hay funcionalidad en la demostración\.','No funciona en la demo.'),(r'edificio de las duchas de niñas','edificio de duchas de las chicas'),
(r'\bEl Drama Club\b','El Club de Teatro'),(r'\bEl Art Club\b','El Club de Arte'),(r'\bArt Club\b','Club de Arte'),(r'\bEl Light Music Club\b','El Club de Música Ligera'),
(r'\bEl Gardening Club\b','El Club de Jardinería'),(r'\bGaming Club\b','Club de Videojuegos'),(r'\bEl Newspaper Club\b','El Club de Periodismo'),(r'\bNewspaper Club\b','Club de Periodismo'),
(r'\bDrama Club\b','Club de Teatro'),(r'\bGardening Club\b','Club de Jardinería'),(r'Club Deportivo','Club de Deportes'),(r'Si te apuntas al Club','Si te unes al Club'),
(r': aprenderá a',': aprenderás a'),(r'Ahora que ha alcanzado','Ahora que alcanzaste'),(r'Rango de idioma','Rango de Lenguaje'),(r'Rango de química','Rango de Química'),
(r'Rango físico','Rango Físico'),(r'Rango de [Pp]sicología','Rango de Psicología'),(r'rango (\d) de biología','rango \\1 de Biología'),
(r'¡¿Está seguro\?!','¡¿Estás segura?!'),(r'Soy más duro de lo que parezco','Soy más dura de lo que parezco'),(r'^¡Elegí una rosa!','¡Conseguiste una rosa!'),
(r'^¡Arreglado un juguete!','¡Arreglaste un juguete!'),(r'^¡Cosí una bufanda!','¡Cosiste una bufanda!'),(r'^Desesperado por la atención','Desesperada por la atención'),
(r'^Obsesionado con exponer','Obsesionada con exponer'),(r'^Sacrificar a los usurpadores\. Reúna','Sacrifica a los usurpadores. Reúne'),(r'como mejor le parezca','como mejor te parezca'),
(r'Planes para instau','Planea instau'),(r'^Violar la ley','Viola la ley'),(r'^Pretende idolatrar','Finge idolatrar'),(r'^Por defecto utiliza la violencia','Siempre recurre a la violencia'),
(r'come bocadillos','come snacks'),
(r'\bEl asesino\b','La asesina'),(r'\bel asesino\b(?= (rápidamente|socializó|ahora|hizo|esperó|decidió|agarró|necesitaba|quería|cometió|empezó|corrió|llevó|investigó|recogió))','la asesina'),(r'¡La reputación del asesino','¡La reputación de la asesina'),
(r"^Levante la lejía con 'Y', agréguela al balde con 'A', l","Recoge la lejía con 'Y', échala al balde con 'A', l"),(r'Apunte su cámara','Apunta tu cámara'),(r'toque el botón','toca el botón'),
(r'^Aplasta las teclas','Presiona repetidamente las teclas'),(r'^Aplasta los botones','Presiona repetidamente los botones'),(r'^Espere a que','Espera a que'),(r'mantén pulsada','mantén presionada'),
(r'Acércate al cubo','Acércate al balde'),(r'a la niña\b','a la chica'),(r'de la niña\b','de la chica'),(r'^Pon una lona','Puso una lona'),(r'^Perfectamente limpio\.','Perfectamente limpia.'),
(r'del Drama Club','del Club de Teatro'),(r'Recoge el cubo','Recoge el balde'),(r'veneno para ratas\.$','veneno para ratas...'),(r'Profundiza en el edificio de las duchas','Entra más al edificio de duchas'),
(r'^Trastornado\. Loco\. Psicópata\.','Trastornada. Loca. Psicópata.'),(r'estás muy equivocado','estás muy equivocada'),(r'¡Quedas despedido!','¡Puedes retirarte!'),
(r'Me informaron que intentó robar algo que no le pertenecía\.','Me informaron que intentaste robar algo que no te pertenecía.'),(r'^Escuche, no puede seguir','Escucha, no puedes seguir'),
(r'¿Qué tan estúpido crees que soy\?','¿Tan estúpida crees que soy?'),(r'con un estudiante con una actitud','con una estudiante con una actitud'),
(r'mientras está cubierto de sangre','cubierta de sangre'),(r'Me siento nervioso con','Me siento nerviosa con'),(r'^¿Por qué me tomas\?','¿Por quién me tomas?'),
(r'"alegar el quinto"','"acogerse al derecho a no declarar"'),(r'^Continúe matando','Sigue matando'),(r'Póngase ropa limpia','Ponte ropa limpia'),(r'^Profundiza en el edificio','Entra más al edificio'),
(r'para barrer el trapeador','para pasar el trapeador'),(r'la falda de una niña','la falda de una chica'),(r'^Fortaleza$','Fuerza'),(r'^Recoge el cubo','Recoge el balde'),
(r'te llevaré con la orientadora','te llevo con la orientadora'),(r'Tienes mucho valor para decir','Hay que tener cara para decir'),(r'^Oh, no, no lo haces, ','¡Ah, no, eso sí que no! '),
(r'eres lo suficientemente ingenuo','soy tan ingenua'),(r'¿Qué eres\? ¿Un disco rayado\?','¿Qué eres, un disco rayado?'),(r'apuntando con tu teléfono a los innombrables de un estudiante','apuntando con tu teléfono bajo la ropa de un estudiante'),
(r'Te estás volviendo bastante cleptómano','Te estás volviendo toda una cleptómana'),(r'Un niño podría ver','Hasta un niño vería'),
(r'¡Te enviaré a casa por el resto del día!','¡Te mando a casa por el resto del día!'),(r'¡Te suspenderé de la escuela','¡Quedas suspendida de la escuela'),
(r'\bmiembro de la facultad\b','profesor'),(r'^E\.\.\. ¡¿disculpe\?!','¡¿P... perdón?!'),
(r'¿Interesado en unirse al club\?','¿Te interesa unirte al club?'),(r'Serás un buen sujeto de prueba, quiero decir\.\.\. miembro','Serás una buena sujeta de prueba, digo... integrante'),
(r'¿Estás interesado en ayudarnos','¿Te interesa ayudarnos'),(r'Bienvenido a bordo','Bienvenida a bordo'),(r'¡Bienvenidos a bordo!','¡Bienvenida a bordo!'),
(r'no hay necesidad de ser tímido! Bueno, cuando estés listo para ser honesto con tus','no hay por qué ser tímida! Bueno, cuando estés lista para ser sincera con tus'),(r'no seas tímido','no seas tímida'),
(r'No te hagas el tonto','No te hagas la tonta'),(r'ya no puedes ser llamado','ya no puedes ser llamada'),(r'Aún eres bienvenido','Sigues siendo bienvenida'),
(r'demasiado bueno para nosotros','demasiado buena para nosotros'),(r'^¡Dulce!','¡Genial!'),(r'^¡Patea traseros!','¡Genial!'),(r'¡Santa mierda','¡Carajo'),
(r'de otro club, tonto\.','de otro club, tonta.'),(r'Bien\. Seguir\. Sal de aquí\. ¡Dejar!','Bien. Anda. Lárgate. ¡Vete!'),(r'Tienes algo de valor\. Salir\.','Qué descaro. Fuera.'),
(r'Continúe, salga de aquí','Anda, lárgate de aquí'),(r'^¿Unirse a nosotros\?','¿Te unes?'),(r'^Que lindo\.','Qué bien.'),(r'Nos sentimos honrados de que se una a nosotros\. Siéntase libre','Es un honor que te unas a nosotros. Siéntete libre'),
(r'Si fuera por mí, diría que no\. Pero nuestro líder','Si fuera por mí, diría que no. Pero nuestra líder'),(r'mi gremio! \.\.\.pero Supongo','mi gremio! ...pero supongo'),
(r'¿Quieres unirte a nosotros\? ¡Eso sería tan delicioso!','¿Quieres unirte a nosotros? ¡Sería un encanto!'),(r'No estoy seguro de cómo decir esto','No sé cómo decir esto'),
(r'Eres un buen sujeto','Eres una buena sujeta'),(r'\bmi pequeña estrella\b','mi pequeña estrella'),(r'Maldiciones\.','¡Maldición!'),
(r'\bNo eres bienvenido\b','No eres bienvenida'),(r'\beres totalmente bienvenido\b','eres más que bienvenida'),(r'\bEres bienvenido\b','Eres bienvenida'),
(r'¡Bienvenidos al Club','¡Bienvenida al Club'),(r'¡Bienvenidos a nuestra','¡Bienvenida a nuestra'),(r'¡Bienvenido\.\.\. a mi guarida','¡Bienvenida... a mi guarida'),
(r'\bestás familiarizado\b','estás familiarizada'),(r'Estás desterrado','Estás desterrada'),(r'vives contigo mismo','vives contigo misma'),
(r'¿Busca un breve respiro','¿Buscas un breve respiro'),(r'Club de Drama','Club de Teatro'),(r'Club del Periódico','Club de Periodismo'),(r'huecograbado','gravure'),
(r'No intentes fingir que todo es normal\. Dejar\.','No intentes fingir que todo es normal. Vete.'),(r'^¡Irse!','¡Vete!'),(r'¡Su conducta reciente','¡Tu conducta reciente'),
(r'\bSeguramente ya estás\b','Seguro que ya estás'),(r'\bniña!','chica!'),(r'Light Music Club','Club de Música Ligera'),
(r'¿Estaría dispuesto a',"¿Estarías dispuesta a"),(r'\bestarías dispuesto\b','estarías dispuesta'),(r'¿Estarías\.\.\. dispuesto','¿Estarías... dispuesta'),
(r'\bEstás dispuesto\b','Estás dispuesta'),(r'\bestás dispuesto\b','estás dispuesta'),(r'\bSi estás dispuesto\b','Si estás dispuesta'),
(r'\bHazte amigo\b','Hazte amiga'),(r'\bhacerte amigo\b','hacerte amiga'),(r'\bte hagas amigo\b','te hagas amiga'),(r'\bte hayas hecho amigo\b','te hayas hecho amiga'),(r'\bte haces amigo\b','te haces amiga'),
(r'¿Eres bueno con','¿Eres buena con'),(r'¡Claro, sé mi invitado!','¡Claro, adelante!'),(r'\bsé mi invitado\b','adelante'),
(r'\bEscuche\.\.\.','Escucha...'),(r'\bpretendías ser rico\b','fingías ser rica'),(r'vete, campesino','vete, plebeya'),
(r'¿En realidad\?','¿De verdad?'),(r'¡¿En realidad\?!','¡¿De verdad?!'),(r'\bImpresionante!','¡Genial!'),
(r'sala de Economía del Hogar','salón de Economía Doméstica'),(r'sala Home Ec','salón de Economía Doméstica'),(r'sala de Home Ec','salón de Economía Doméstica'),
(r'consejero vocacional','orientadora'),(r'\bal consejero\b','a la orientadora'),(r'\bEl consejero\b','La orientadora'),(r'\bel consejero\b','la orientadora'),
]
ids=set(Path(sys.argv[1]).read_text().split())
d=Path('../traducciones/es')
for f,ab in [('Traduccion_previa.txt','P'),('Traduccion_previa_escenas.txt','E'),('Traduccion_previa_juego.txt','J')]:
    p=d/f; raw=p.read_bytes(); bom=raw.startswith(b'\xef\xbb\xbf'); ls=raw.decode('utf-8-sig').splitlines(); n=0
    for i,l in enumerate(ls):
        if f"{ab}{i+1}" not in ids: continue
        j=buscar_igual(l)
        if j<=0: continue
        v=l[j+1:]; v0=v
        for a,b in R: v=re.sub(a,b,v)
        v=v.replace('¡¡Genial!','¡Genial!')
        if v!=v0: ls[i]=l[:j]+'='+v; n+=1
    p.write_text(('﻿' if bom else '')+'\n'.join(ls)+'\n',encoding='utf-8'); print(f,n)
