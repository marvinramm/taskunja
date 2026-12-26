# Single source of truth for all app translations.
# Run:  python tools/strings.py   -> regenerates app/src/main/res/values*/strings.xml,
#       windows/Taskunja.App/Strings/*/Resources.resw and linux/Taskunja.Linux/Strings/*.json
# Columns: key, en, de, es, fr, it, nl, pt-BR, pl
import os

LANGS = ["en", "de", "es", "fr", "it", "nl", "pt-BR", "pl"]
FOLDER = {"en": "values", "de": "values-de", "es": "values-es", "fr": "values-fr", "it": "values-it",
          "nl": "values-nl", "pt-BR": "values-pt-rBR", "pl": "values-pl"}

S = [
("app_label", "Taskunja", "Taskunja", "Taskunja", "Taskunja", "Taskunja", "Taskunja", "Taskunja", "Taskunja"),
("tab_today", "Today", "Heute", "Hoy", "Aujourd'hui", "Oggi", "Vandaag", "Hoje", "Dziś"),
("tab_upcoming", "Upcoming", "Demnächst", "Próximas", "À venir", "In arrivo", "Binnenkort", "Próximas", "Nadchodzące"),
("tab_projects", "Projects", "Projekte", "Proyectos", "Projets", "Progetti", "Projecten", "Projetos", "Projekty"),
("tab_search", "Search", "Suche", "Buscar", "Recherche", "Cerca", "Zoeken", "Buscar", "Szukaj"),
("settings", "Settings", "Einstellungen", "Ajustes", "Paramètres", "Impostazioni", "Instellingen", "Configurações", "Ustawienia"),
("back", "Back", "Zurück", "Atrás", "Retour", "Indietro", "Terug", "Voltar", "Wstecz"),
("ok", "OK", "OK", "Aceptar", "OK", "OK", "OK", "OK", "OK"),
("cancel", "Cancel", "Abbrechen", "Cancelar", "Annuler", "Annulla", "Annuleren", "Cancelar", "Anuluj"),
("next", "Next", "Weiter", "Siguiente", "Suivant", "Avanti", "Volgende", "Próximo", "Dalej"),
("add", "Add", "Hinzufügen", "Añadir", "Ajouter", "Aggiungi", "Toevoegen", "Adicionar", "Dodaj"),
("create", "Create", "Erstellen", "Crear", "Créer", "Crea", "Aanmaken", "Criar", "Utwórz"),
("delete", "Delete", "Löschen", "Eliminar", "Supprimer", "Elimina", "Verwijderen", "Excluir", "Usuń"),
("remove", "Remove", "Entfernen", "Quitar", "Retirer", "Rimuovi", "Verwijderen", "Remover", "Usuń"),
("done", "Done", "Fertig", "Listo", "Terminé", "Fatto", "Klaar", "Concluído", "Gotowe"),
("send", "Send", "Senden", "Enviar", "Envoyer", "Invia", "Versturen", "Enviar", "Wyślij"),
("share", "Share", "Teilen", "Compartir", "Partager", "Condividi", "Delen", "Compartilhar", "Udostępnij"),
("undo", "Undo", "Rückgängig", "Deshacer", "Annuler", "Annulla", "Ongedaan maken", "Desfazer", "Cofnij"),
("save", "Save", "Speichern", "Guardar", "Enregistrer", "Salva", "Opslaan", "Salvar", "Zapisz"),
("title", "Title", "Titel", "Título", "Titre", "Titolo", "Titel", "Título", "Tytuł"),
("not_set", "Not set", "Nicht gesetzt", "Sin definir", "Non défini", "Non impostato", "Niet ingesteld", "Não definido", "Nie ustawiono"),
("expand", "Show", "Anzeigen", "Mostrar", "Afficher", "Mostra", "Tonen", "Mostrar", "Pokaż"),
("collapse", "Hide", "Ausblenden", "Ocultar", "Masquer", "Nascondi", "Verbergen", "Ocultar", "Ukryj"),
("tomorrow", "Tomorrow", "Morgen", "Mañana", "Demain", "Domani", "Morgen", "Amanhã", "Jutro"),
("days", "days", "Tage", "días", "jours", "giorni", "dagen", "dias", "dni"),
("today_keyword", "today", "heute", "hoy", "aujourd'hui", "oggi", "vandaag", "hoje", "dziś"),

("greeting_morning", "Good morning", "Guten Morgen", "Buenos días", "Bonjour", "Buongiorno", "Goedemorgen", "Bom dia", "Dzień dobry"),
("greeting_day", "Hello", "Hallo", "Hola", "Salut", "Ciao", "Hallo", "Olá", "Cześć"),
("greeting_evening", "Good evening", "Guten Abend", "Buenas tardes", "Bonsoir", "Buonasera", "Goedenavond", "Boa noite", "Dobry wieczór"),
("section_overdue", "Overdue (%d)", "Überfällig (%d)", "Vencidas (%d)", "En retard (%d)", "Scadute (%d)", "Te laat (%d)", "Atrasadas (%d)", "Zaległe (%d)"),
("section_today", "Today (%d)", "Heute (%d)", "Hoy (%d)", "Aujourd'hui (%d)", "Oggi (%d)", "Vandaag (%d)", "Hoje (%d)", "Dziś (%d)"),
("section_favorites", "Favorites", "Favoriten", "Favoritos", "Favoris", "Preferiti", "Favorieten", "Favoritos", "Ulubione"),
("section_later", "Later", "Später", "Más tarde", "Plus tard", "Più avanti", "Later", "Mais tarde", "Później"),
("section_no_date", "No due date", "Ohne Fälligkeit", "Sin fecha", "Sans échéance", "Senza scadenza", "Geen vervaldatum", "Sem prazo", "Bez terminu"),
("section_done", "Done (%d)", "Erledigt (%d)", "Hechas (%d)", "Terminées (%d)", "Completate (%d)", "Voltooid (%d)", "Concluídas (%d)", "Ukończone (%d)"),
("move_all_to_today", "All to today", "Alle auf heute", "Todo a hoy", "Tout à aujourd'hui", "Tutte a oggi", "Alles naar vandaag", "Tudo para hoje", "Wszystko na dziś"),
("empty_today_title", "Nothing left for today", "Für heute ist nichts mehr offen", "No queda nada para hoy", "Plus rien pour aujourd'hui", "Niente da fare per oggi", "Niets meer voor vandaag", "Nada pendente para hoje", "Na dziś nic nie zostało"),
("empty_today_subtitle", "Enjoy your free time – or plan something new with the + button.", "Genieß die freie Zeit – oder plane mit dem + etwas Neues.", "Disfruta tu tiempo libre o planea algo nuevo con el botón +.", "Profite de ton temps libre – ou planifie quelque chose avec le bouton +.", "Goditi il tempo libero oppure pianifica qualcosa con il pulsante +.", "Geniet van je vrije tijd – of plan iets nieuws met de +-knop.", "Aproveite o tempo livre – ou planeje algo novo com o botão +.", "Ciesz się wolnym czasem – albo zaplanuj coś nowego przyciskiem +."),
("empty_all_title", "All done!", "Alles erledigt!", "¡Todo hecho!", "Tout est fait !", "Tutto fatto!", "Alles klaar!", "Tudo pronto!", "Wszystko zrobione!"),
("empty_all_subtitle", "You have no open tasks.", "Du hast keine offenen Aufgaben.", "No tienes tareas pendientes.", "Tu n'as aucune tâche ouverte.", "Non hai attività aperte.", "Je hebt geen openstaande taken.", "Você não tem tarefas abertas.", "Nie masz otwartych zadań."),
("empty_day", "No tasks on this day", "Keine Aufgaben an diesem Tag", "No hay tareas este día", "Aucune tâche ce jour-là", "Nessuna attività in questo giorno", "Geen taken op deze dag", "Nenhuma tarefa neste dia", "Brak zadań tego dnia"),
("empty_project", "No open tasks in this project", "Keine offenen Aufgaben in diesem Projekt", "No hay tareas pendientes en este proyecto", "Aucune tâche ouverte dans ce projet", "Nessuna attività aperta in questo progetto", "Geen openstaande taken in dit project", "Nenhuma tarefa aberta neste projeto", "Brak otwartych zadań w tym projekcie"),

("task_created", "Task created", "Aufgabe erstellt", "Tarea creada", "Tâche créée", "Attività creata", "Taak aangemaakt", "Tarefa criada", "Zadanie utworzone"),
("task_done", "“%s” done", "„%s“ erledigt", "«%s» hecha", "« %s » terminée", "«%s» completata", "‘%s’ voltooid", "“%s” concluída", "„%s” ukończone"),
("task_done_repeat", "“%s” done – it will come back on its next date", "„%s“ erledigt – sie kommt zum nächsten Termin wieder", "«%s» hecha – volverá en su próxima fecha", "« %s » terminée – elle reviendra à sa prochaine date", "«%s» completata – tornerà alla prossima data", "‘%s’ voltooid – komt terug op de volgende datum", "“%s” concluída – voltará na próxima data", "„%s” ukończone – wróci w następnym terminie"),
("task_rescheduled", "Task rescheduled", "Aufgabe verschoben", "Tarea reprogramada", "Tâche reportée", "Attività riprogrammata", "Taak verplaatst", "Tarefa reagendada", "Zadanie przełożone"),
("task_deleted", "Task deleted", "Aufgabe gelöscht", "Tarea eliminada", "Tâche supprimée", "Attività eliminata", "Taak verwijderd", "Tarefa excluída", "Zadanie usunięte"),
("task_not_found", "Task not found", "Aufgabe nicht gefunden", "Tarea no encontrada", "Tâche introuvable", "Attività non trovata", "Taak niet gevonden", "Tarefa não encontrada", "Nie znaleziono zadania"),
("needs_sync_first", "This task has not been synced yet – please try again once you are online.", "Diese Aufgabe ist noch nicht synchronisiert – bitte versuche es erneut, sobald du online bist.", "Esta tarea aún no se ha sincronizado; inténtalo de nuevo cuando estés en línea.", "Cette tâche n'est pas encore synchronisée – réessaie une fois en ligne.", "Questa attività non è ancora sincronizzata: riprova quando sei online.", "Deze taak is nog niet gesynchroniseerd – probeer het opnieuw zodra je online bent.", "Esta tarefa ainda não foi sincronizada – tente novamente quando estiver online.", "To zadanie nie jest jeszcze zsynchronizowane – spróbuj ponownie, gdy będziesz online."),

("new_task", "New task", "Neue Aufgabe", "Nueva tarea", "Nouvelle tâche", "Nuova attività", "Nieuwe taak", "Nova tarefa", "Nowe zadanie"),
("quick_add_hint", "e.g. Call Anna tomorrow 6pm *work !3", "z. B. Anna anrufen morgen 18 Uhr *arbeit !3", "p. ej. Llamar a Ana mañana *trabajo !3", "ex. Appeler Anna demain *travail !3", "es. Chiamare Anna domani *lavoro !3", "bijv. Anna bellen morgen *werk !3", "ex.: Ligar para Ana amanhã *trabalho !3", "np. Zadzwonić do Anny jutro *praca !3"),
("quick_add_help_title", "Quick Add Magic", "Quick Add Magic", "Quick Add Magic", "Quick Add Magic", "Quick Add Magic", "Quick Add Magic", "Quick Add Magic", "Quick Add Magic"),
("quick_add_help",
 "Dates: today, tomorrow, monday, next week, in 3 days, 24.12., 2026-12-24\nTimes: at 6pm, 18:30\nRepeat: daily, every week, every 3 days, monthly\nLabels: *label or *\"two words\"\nProject: +project\nPriority: !1 … !5",
 "Datum: heute, morgen, übermorgen, Montag, nächste Woche, in 3 Tagen, 24.12., 2026-12-24\nUhrzeit: um 18 Uhr, 18:30\nWiederholung: täglich, jede Woche, alle 3 Tage, monatlich\nLabels: *label oder *\"zwei Wörter\"\nProjekt: +projekt\nPriorität: !1 … !5",
 "Fechas: hoy, mañana, pasado mañana, 24.12., 2026-12-24 (y en inglés: monday, next week, in 3 days)\nHoras: 18:30, at 6pm\nRepetir: daily, every week, every 3 days, monthly\nEtiquetas: *etiqueta o *\"dos palabras\"\nProyecto: +proyecto\nPrioridad: !1 … !5",
 "Dates : aujourd'hui, demain, après-demain, 24.12., 2026-12-24 (et en anglais : monday, next week, in 3 days)\nHeures : 18:30, at 6pm\nRépétition : daily, every week, every 3 days, monthly\nÉtiquettes : *étiquette ou *\"deux mots\"\nProjet : +projet\nPriorité : !1 … !5",
 "Date: oggi, domani, dopodomani, 24.12., 2026-12-24 (e in inglese: monday, next week, in 3 days)\nOrari: 18:30, at 6pm\nRipetizione: daily, every week, every 3 days, monthly\nEtichette: *etichetta o *\"due parole\"\nProgetto: +progetto\nPriorità: !1 … !5",
 "Datums: vandaag, morgen, overmorgen, 24.12., 2026-12-24 (en in het Engels: monday, next week, in 3 days)\nTijden: 18:30, at 6pm\nHerhalen: daily, every week, every 3 days, monthly\nLabels: *label of *\"twee woorden\"\nProject: +project\nPrioriteit: !1 … !5",
 "Datas: hoje, amanhã, depois de amanhã, 24.12., 2026-12-24 (e em inglês: monday, next week, in 3 days)\nHorários: 18:30, at 6pm\nRepetir: daily, every week, every 3 days, monthly\nEtiquetas: *etiqueta ou *\"duas palavras\"\nProjeto: +projeto\nPrioridade: !1 … !5",
 "Daty: dziś, jutro, pojutrze, 24.12., 2026-12-24 (oraz po angielsku: monday, next week, in 3 days)\nGodziny: 18:30, at 6pm\nPowtarzanie: daily, every week, every 3 days, monthly\nEtykiety: *etykieta lub *\"dwa słowa\"\nProjekt: +projekt\nPriorytet: !1 … !5"),
("default_project", "Default project", "Standardprojekt", "Proyecto predeterminado", "Projet par défaut", "Progetto predefinito", "Standaardproject", "Projeto padrão", "Domyślny projekt"),
("repeating", "Repeating", "Wiederholt sich", "Se repite", "Récurrente", "Ricorrente", "Herhalend", "Recorrente", "Powtarzające się"),
("please_login_first", "Please sign in to Taskunja first.", "Bitte melde dich zuerst in Taskunja an.", "Inicia sesión en Taskunja primero.", "Connecte-toi d'abord à Taskunja.", "Accedi prima a Taskunja.", "Log eerst in bij Taskunja.", "Entre no Taskunja primeiro.", "Najpierw zaloguj się w Taskunja."),

("new_project", "New project", "Neues Projekt", "Nuevo proyecto", "Nouveau projet", "Nuovo progetto", "Nieuw project", "Novo projeto", "Nowy projekt"),
("no_parent_project", "No parent project", "Kein übergeordnetes Projekt", "Sin proyecto superior", "Aucun projet parent", "Nessun progetto padre", "Geen bovenliggend project", "Sem projeto pai", "Brak projektu nadrzędnego"),
("no_projects", "No projects yet", "Noch keine Projekte", "Aún no hay proyectos", "Aucun projet pour l'instant", "Ancora nessun progetto", "Nog geen projecten", "Nenhum projeto ainda", "Brak projektów"),
("no_projects_hint", "Pull down to sync or create your first project.", "Zum Synchronisieren nach unten ziehen oder erstes Projekt anlegen.", "Desliza hacia abajo para sincronizar o crea tu primer proyecto.", "Tire vers le bas pour synchroniser ou crée ton premier projet.", "Trascina verso il basso per sincronizzare o crea il tuo primo progetto.", "Trek omlaag om te synchroniseren of maak je eerste project.", "Puxe para baixo para sincronizar ou crie seu primeiro projeto.", "Przeciągnij w dół, aby zsynchronizować, lub utwórz pierwszy projekt."),
("saved_filters", "Saved filters", "Gespeicherte Filter", "Filtros guardados", "Filtres enregistrés", "Filtri salvati", "Opgeslagen filters", "Filtros salvos", "Zapisane filtry"),
("view_list", "List view", "Listenansicht", "Vista de lista", "Vue liste", "Vista elenco", "Lijstweergave", "Lista", "Widok listy"),
("view_kanban", "Kanban view", "Kanban-Ansicht", "Vista Kanban", "Vue Kanban", "Vista Kanban", "Kanbanweergave", "Kanban", "Widok Kanban"),
("sort", "Sort", "Sortieren", "Ordenar", "Trier", "Ordina", "Sorteren", "Ordenar", "Sortuj"),
("sort_due", "Due date", "Fälligkeit", "Fecha", "Échéance", "Scadenza", "Vervaldatum", "Prazo", "Termin"),
("sort_priority", "Priority", "Priorität", "Prioridad", "Priorité", "Priorità", "Prioriteit", "Prioridade", "Priorytet"),
("sort_title", "Title", "Titel", "Título", "Titre", "Titolo", "Titel", "Título", "Tytuł"),
("sort_created", "Newest first", "Neueste zuerst", "Más recientes", "Plus récentes", "Più recenti", "Nieuwste eerst", "Mais recentes", "Najnowsze"),
("show_done", "Show done tasks", "Erledigte anzeigen", "Mostrar hechas", "Afficher les terminées", "Mostra completate", "Voltooide tonen", "Mostrar concluídas", "Pokaż ukończone"),
("hide_done", "Hide done tasks", "Erledigte ausblenden", "Ocultar hechas", "Masquer les terminées", "Nascondi completate", "Voltooide verbergen", "Ocultar concluídas", "Ukryj ukończone"),
("new_bucket", "New column", "Neue Spalte", "Nueva columna", "Nouvelle colonne", "Nuova colonna", "Nieuwe kolom", "Nova coluna", "Nowa kolumna"),
("move_to", "Move to", "Verschieben nach", "Mover a", "Déplacer vers", "Sposta in", "Verplaatsen naar", "Mover para", "Przenieś do"),

("project", "Project", "Projekt", "Proyecto", "Projet", "Progetto", "Project", "Projeto", "Projekt"),
("due_date", "Due", "Fällig", "Vence", "Échéance", "Scadenza", "Vervalt", "Prazo", "Termin"),
("start_date", "Start", "Beginn", "Inicio", "Début", "Inizio", "Start", "Início", "Początek"),
("end_date", "End", "Ende", "Fin", "Fin", "Fine", "Einde", "Fim", "Koniec"),
("due_at", "Due %s", "Fällig %s", "Vence %s", "Échéance %s", "Scade %s", "Vervalt %s", "Prazo %s", "Termin %s"),
("reminders", "Reminders", "Erinnerungen", "Recordatorios", "Rappels", "Promemoria", "Herinneringen", "Lembretes", "Przypomnienia"),
("add_reminder", "Add reminder", "Erinnerung hinzufügen", "Añadir recordatorio", "Ajouter un rappel", "Aggiungi promemoria", "Herinnering toevoegen", "Adicionar lembrete", "Dodaj przypomnienie"),
("reminder_at_due", "At due time", "Zur Fälligkeit", "Al vencer", "À l'échéance", "Alla scadenza", "Op vervaltijd", "No prazo", "W terminie"),
("reminder_15_min", "15 minutes before", "15 Minuten vorher", "15 minutos antes", "15 minutes avant", "15 minuti prima", "15 minuten vooraf", "15 minutos antes", "15 minut wcześniej"),
("reminder_1_hour", "1 hour before", "1 Stunde vorher", "1 hora antes", "1 heure avant", "1 ora prima", "1 uur vooraf", "1 hora antes", "1 godzinę wcześniej"),
("reminder_1_day", "1 day before", "1 Tag vorher", "1 día antes", "1 jour avant", "1 giorno prima", "1 dag vooraf", "1 dia antes", "1 dzień wcześniej"),
("reminder_custom", "Pick date & time…", "Datum & Uhrzeit wählen…", "Elegir fecha y hora…", "Choisir date et heure…", "Scegli data e ora…", "Datum en tijd kiezen…", "Escolher data e hora…", "Wybierz datę i godzinę…"),
("reminder_at", "At %s", "Bei %s", "Al %s", "À %s", "A %s", "Bij %s", "Em %s", "W %s"),
("reminder_before", "%1$s before %2$s", "%1$s vor %2$s", "%1$s antes de %2$s", "%1$s avant %2$s", "%1$s prima di %2$s", "%1$s vóór %2$s", "%1$s antes de %2$s", "%1$s przed: %2$s"),
("reminder_after", "%1$s after %2$s", "%1$s nach %2$s", "%1$s después de %2$s", "%1$s après %2$s", "%1$s dopo %2$s", "%1$s na %2$s", "%1$s depois de %2$s", "%1$s po: %2$s"),
("repeat", "Repeat", "Wiederholung", "Repetir", "Répétition", "Ripetizione", "Herhalen", "Repetir", "Powtarzanie"),
("repeat_none", "Does not repeat", "Keine Wiederholung", "No se repite", "Ne se répète pas", "Non si ripete", "Herhaalt niet", "Não se repete", "Nie powtarza się"),
("repeat_daily", "Daily", "Täglich", "Diariamente", "Tous les jours", "Ogni giorno", "Dagelijks", "Diariamente", "Codziennie"),
("repeat_weekly", "Weekly", "Wöchentlich", "Semanalmente", "Toutes les semaines", "Ogni settimana", "Wekelijks", "Semanalmente", "Co tydzień"),
("repeat_biweekly", "Every 2 weeks", "Alle 2 Wochen", "Cada 2 semanas", "Toutes les 2 semaines", "Ogni 2 settimane", "Elke 2 weken", "A cada 2 semanas", "Co 2 tygodnie"),
("repeat_monthly", "Monthly", "Monatlich", "Mensualmente", "Tous les mois", "Ogni mese", "Maandelijks", "Mensalmente", "Co miesiąc"),
("repeat_yearly", "Yearly", "Jährlich", "Anualmente", "Tous les ans", "Ogni anno", "Jaarlijks", "Anualmente", "Co rok"),
("repeat_every_n_days", "Every %d days", "Alle %d Tage", "Cada %d días", "Tous les %d jours", "Ogni %d giorni", "Elke %d dagen", "A cada %d dias", "Co %d dni"),
("repeat_every_n_hours", "Every %d hours", "Alle %d Stunden", "Cada %d horas", "Toutes les %d heures", "Ogni %d ore", "Elke %d uur", "A cada %d horas", "Co %d godz."),
("repeat_custom_prefix", "Every", "Alle", "Cada", "Tous les", "Ogni", "Elke", "A cada", "Co"),
("repeat_from_done", "from completion date", "ab Erledigung", "desde la finalización", "à partir de la fin", "dal completamento", "vanaf voltooiing", "a partir da conclusão", "od ukończenia"),
("priority", "Priority", "Priorität", "Prioridad", "Priorité", "Priorità", "Prioriteit", "Prioridade", "Priorytet"),
("priority_0", "None", "Keine", "Ninguna", "Aucune", "Nessuna", "Geen", "Nenhuma", "Brak"),
("priority_1", "Low", "Niedrig", "Baja", "Basse", "Bassa", "Laag", "Baixa", "Niski"),
("priority_2", "Medium", "Mittel", "Media", "Moyenne", "Media", "Gemiddeld", "Média", "Średni"),
("priority_3", "High", "Hoch", "Alta", "Haute", "Alta", "Hoog", "Alta", "Wysoki"),
("priority_4", "Urgent", "Dringend", "Urgente", "Urgente", "Urgente", "Dringend", "Urgente", "Pilny"),
("priority_5", "DO NOW", "SOFORT", "¡YA!", "MAINTENANT", "SUBITO", "NU DOEN", "AGORA", "TERAZ"),
("labels", "Labels", "Labels", "Etiquetas", "Étiquettes", "Etichette", "Labels", "Etiquetas", "Etykiety"),
("add_label", "Add label", "Label hinzufügen", "Añadir etiqueta", "Ajouter une étiquette", "Aggiungi etichetta", "Label toevoegen", "Adicionar etiqueta", "Dodaj etykietę"),
("label_search_or_create", "Search or create label", "Label suchen oder erstellen", "Buscar o crear etiqueta", "Rechercher ou créer une étiquette", "Cerca o crea etichetta", "Label zoeken of aanmaken", "Buscar ou criar etiqueta", "Szukaj lub utwórz etykietę"),
("create_label", "Create “%s”", "„%s“ erstellen", "Crear «%s»", "Créer « %s »", "Crea «%s»", "‘%s’ aanmaken", "Criar “%s”", "Utwórz „%s”"),
("progress", "Progress", "Fortschritt", "Progreso", "Progression", "Avanzamento", "Voortgang", "Progresso", "Postęp"),
("color", "Color", "Farbe", "Color", "Couleur", "Colore", "Kleur", "Cor", "Kolor"),
("favorite", "Favorite", "Favorit", "Favorito", "Favori", "Preferito", "Favoriet", "Favorito", "Ulubione"),
("description", "Description", "Beschreibung", "Descripción", "Description", "Descrizione", "Beschrijving", "Descrição", "Opis"),
("description_hint", "Add notes…", "Notizen hinzufügen…", "Añadir notas…", "Ajouter des notes…", "Aggiungi note…", "Notities toevoegen…", "Adicionar notas…", "Dodaj notatki…"),
("attachments_count", "Attachments (%d)", "Anhänge (%d)", "Adjuntos (%d)", "Pièces jointes (%d)", "Allegati (%d)", "Bijlagen (%d)", "Anexos (%d)", "Załączniki (%d)"),
("add_attachment", "Add attachment", "Anhang hinzufügen", "Añadir adjunto", "Ajouter une pièce jointe", "Aggiungi allegato", "Bijlage toevoegen", "Adicionar anexo", "Dodaj załącznik"),
("no_app_for_file", "No app found to open this file", "Keine App zum Öffnen dieser Datei gefunden", "No hay ninguna app para abrir este archivo", "Aucune application pour ouvrir ce fichier", "Nessuna app per aprire questo file", "Geen app gevonden om dit bestand te openen", "Nenhum app para abrir este arquivo", "Brak aplikacji do otwarcia tego pliku"),
("comments_count", "Comments (%d)", "Kommentare (%d)", "Comentarios (%d)", "Commentaires (%d)", "Commenti (%d)", "Reacties (%d)", "Comentários (%d)", "Komentarze (%d)"),
("comment_hint", "Write a comment…", "Kommentar schreiben…", "Escribe un comentario…", "Écrire un commentaire…", "Scrivi un commento…", "Schrijf een reactie…", "Escreva um comentário…", "Napisz komentarz…"),
("created_at", "Created %s", "Erstellt %s", "Creada %s", "Créée %s", "Creata %s", "Aangemaakt %s", "Criada %s", "Utworzono %s"),
("updated_at", "Updated %s", "Geändert %s", "Actualizada %s", "Modifiée %s", "Modificata %s", "Gewijzigd %s", "Atualizada %s", "Zmieniono %s"),
("not_synced_yet", "Not synced yet", "Noch nicht synchronisiert", "Aún no sincronizada", "Pas encore synchronisée", "Non ancora sincronizzata", "Nog niet gesynchroniseerd", "Ainda não sincronizada", "Jeszcze nie zsynchronizowano"),
("open_in_browser", "Open in browser", "Im Browser öffnen", "Abrir en el navegador", "Ouvrir dans le navigateur", "Apri nel browser", "Openen in browser", "Abrir no navegador", "Otwórz w przeglądarce"),
("delete_task_title", "Delete task?", "Aufgabe löschen?", "¿Eliminar tarea?", "Supprimer la tâche ?", "Eliminare l'attività?", "Taak verwijderen?", "Excluir tarefa?", "Usunąć zadanie?"),
("delete_task_text", "“%s” will be deleted on the server as well.", "„%s“ wird auch auf dem Server gelöscht.", "«%s» también se eliminará en el servidor.", "« %s » sera aussi supprimée sur le serveur.", "«%s» verrà eliminata anche sul server.", "‘%s’ wordt ook op de server verwijderd.", "“%s” também será excluída no servidor.", "„%s” zostanie usunięte także na serwerze."),

("search_hint", "Search tasks, labels, #identifiers", "Aufgaben, Labels, #Kennungen suchen", "Buscar tareas, etiquetas, #identificadores", "Rechercher tâches, étiquettes, #identifiants", "Cerca attività, etichette, #identificatori", "Zoek taken, labels, #ID's", "Buscar tarefas, etiquetas, #identificadores", "Szukaj zadań, etykiet, #identyfikatorów"),
("search_empty", "No matching tasks", "Keine passenden Aufgaben", "No hay tareas coincidentes", "Aucune tâche correspondante", "Nessuna attività corrispondente", "Geen overeenkomende taken", "Nenhuma tarefa encontrada", "Brak pasujących zadań"),

("login_subtitle", "A modern Android client for your Vikunja server", "Ein moderner Android-Client für deinen Vikunja-Server", "Un cliente Android moderno para tu servidor Vikunja", "Un client Android moderne pour ton serveur Vikunja", "Un client Android moderno per il tuo server Vikunja", "Een moderne Android-client voor je Vikunja-server", "Um cliente Android moderno para o seu servidor Vikunja", "Nowoczesny klient Androida dla Twojego serwera Vikunja"),
("server_url", "Vikunja server", "Vikunja-Server", "Servidor Vikunja", "Serveur Vikunja", "Server Vikunja", "Vikunja-server", "Servidor Vikunja", "Serwer Vikunja"),
("connect", "Connect", "Verbinden", "Conectar", "Se connecter", "Connetti", "Verbinden", "Conectar", "Połącz"),
("server_found", "Vikunja %s found", "Vikunja %s gefunden", "Vikunja %s encontrado", "Vikunja %s trouvé", "Vikunja %s trovato", "Vikunja %s gevonden", "Vikunja %s encontrado", "Znaleziono Vikunja %s"),
("oidc_hint", "Your server uses single sign-on (%s). SSO users: create an API token in the Vikunja web settings and use the “API token” tab.", "Dein Server nutzt Single Sign-on (%s). SSO-Nutzer: Erstelle in den Vikunja-Einstellungen im Browser einen API-Token und nutze den Reiter „API-Token“.", "Tu servidor usa inicio de sesión único (%s). Usuarios SSO: crea un token de API en los ajustes web de Vikunja y usa la pestaña «Token de API».", "Ton serveur utilise l'authentification unique (%s). Utilisateurs SSO : crée un jeton d'API dans les paramètres web de Vikunja et utilise l'onglet « Jeton d'API ».", "Il tuo server usa il single sign-on (%s). Utenti SSO: crea un token API nelle impostazioni web di Vikunja e usa la scheda «Token API».", "Je server gebruikt single sign-on (%s). SSO-gebruikers: maak een API-token aan in de webinstellingen van Vikunja en gebruik het tabblad ‘API-token’.", "Seu servidor usa login único (%s). Usuários SSO: crie um token de API nas configurações web do Vikunja e use a aba “Token de API”.", "Twój serwer używa logowania jednokrotnego (%s). Użytkownicy SSO: utwórz token API w ustawieniach webowych Vikunja i użyj karty „Token API”."),
("login_password", "Password", "Passwort", "Contraseña", "Mot de passe", "Password", "Wachtwoord", "Senha", "Hasło"),
("login_token", "API token", "API-Token", "Token de API", "Jeton d'API", "Token API", "API-token", "Token de API", "Token API"),
("username", "Username or email", "Benutzername oder E-Mail", "Usuario o correo", "Nom d'utilisateur ou e-mail", "Nome utente o email", "Gebruikersnaam of e-mail", "Usuário ou e-mail", "Nazwa użytkownika lub e-mail"),
("password", "Password", "Passwort", "Contraseña", "Mot de passe", "Password", "Wachtwoord", "Senha", "Hasło"),
("totp_optional", "2FA code (if enabled)", "2FA-Code (falls aktiviert)", "Código 2FA (si está activado)", "Code 2FA (si activé)", "Codice 2FA (se attivo)", "2FA-code (indien ingeschakeld)", "Código 2FA (se ativado)", "Kod 2FA (jeśli włączony)"),
("create_api_token", "Stay signed in permanently", "Dauerhaft angemeldet bleiben", "Mantener la sesión iniciada", "Rester connecté en permanence", "Resta sempre connesso", "Permanent ingelogd blijven", "Manter conectado permanentemente", "Pozostań zalogowany na stałe"),
("create_api_token_desc", "Creates a dedicated API token for this device instead of a session that expires.", "Erstellt einen eigenen API-Token für dieses Gerät statt einer Sitzung, die abläuft.", "Crea un token de API propio para este dispositivo en lugar de una sesión que caduca.", "Crée un jeton d'API dédié à cet appareil au lieu d'une session qui expire.", "Crea un token API dedicato a questo dispositivo invece di una sessione che scade.", "Maakt een eigen API-token voor dit apparaat in plaats van een sessie die verloopt.", "Cria um token de API próprio para este dispositivo em vez de uma sessão que expira.", "Tworzy osobny token API dla tego urządzenia zamiast wygasającej sesji."),
("api_token", "API token", "API-Token", "Token de API", "Jeton d'API", "Token API", "API-token", "Token de API", "Token API"),
("api_token_hint", "Create a token in Vikunja under Settings → API tokens. It needs at least the permissions for projects, tasks, labels and comments.", "Erstelle in Vikunja unter Einstellungen → API-Tokens einen Token. Er braucht mindestens die Rechte für Projekte, Aufgaben, Labels und Kommentare.", "Crea un token en Vikunja en Ajustes → Tokens de API. Necesita al menos permisos para proyectos, tareas, etiquetas y comentarios.", "Crée un jeton dans Vikunja sous Paramètres → Jetons d'API. Il lui faut au moins les droits sur les projets, tâches, étiquettes et commentaires.", "Crea un token in Vikunja in Impostazioni → Token API. Servono almeno i permessi per progetti, attività, etichette e commenti.", "Maak in Vikunja een token aan onder Instellingen → API-tokens. Het heeft minimaal rechten nodig voor projecten, taken, labels en reacties.", "Crie um token no Vikunja em Configurações → Tokens de API. Ele precisa de permissões para projetos, tarefas, etiquetas e comentários.", "Utwórz token w Vikunja w Ustawienia → Tokeny API. Potrzebuje co najmniej uprawnień do projektów, zadań, etykiet i komentarzy."),
("login", "Sign in", "Anmelden", "Iniciar sesión", "Se connecter", "Accedi", "Inloggen", "Entrar", "Zaloguj"),
("change_server", "Use a different server", "Anderen Server verwenden", "Usar otro servidor", "Utiliser un autre serveur", "Usa un altro server", "Andere server gebruiken", "Usar outro servidor", "Użyj innego serwera"),
("made_by", "Made with ♥ by Marvin Ramm · Open Source (Apache 2.0)", "Mit ♥ entwickelt von Marvin Ramm · Open Source (Apache 2.0)", "Hecho con ♥ por Marvin Ramm · Código abierto (Apache 2.0)", "Fait avec ♥ par Marvin Ramm · Open source (Apache 2.0)", "Fatto con ♥ da Marvin Ramm · Open source (Apache 2.0)", "Gemaakt met ♥ door Marvin Ramm · Open source (Apache 2.0)", "Feito com ♥ por Marvin Ramm · Código aberto (Apache 2.0)", "Stworzone z ♥ przez Marvina Ramma · Open source (Apache 2.0)"),

("account", "Account", "Konto", "Cuenta", "Compte", "Account", "Account", "Conta", "Konto"),
("auth_api_token_auto", "Signed in with a device API token", "Angemeldet mit Geräte-API-Token", "Sesión con token de API del dispositivo", "Connecté avec un jeton d'API de l'appareil", "Accesso con token API del dispositivo", "Ingelogd met een apparaat-API-token", "Conectado com token de API do dispositivo", "Zalogowano tokenem API urządzenia"),
("auth_token", "Signed in with a session or your own token", "Angemeldet mit Sitzung oder eigenem Token", "Sesión con sesión o token propio", "Connecté avec une session ou ton propre jeton", "Accesso con sessione o token personale", "Ingelogd met sessie of eigen token", "Conectado com sessão ou token próprio", "Zalogowano sesją lub własnym tokenem"),
("appearance", "Appearance", "Darstellung", "Apariencia", "Apparence", "Aspetto", "Weergave", "Aparência", "Wygląd"),
("theme_system", "System", "System", "Sistema", "Système", "Sistema", "Systeem", "Sistema", "System"),
("theme_light", "Light", "Hell", "Claro", "Clair", "Chiaro", "Licht", "Claro", "Jasny"),
("theme_dark", "Dark", "Dunkel", "Oscuro", "Sombre", "Scuro", "Donker", "Escuro", "Ciemny"),
("dynamic_color", "Dynamic colors", "Dynamische Farben", "Colores dinámicos", "Couleurs dynamiques", "Colori dinamici", "Dynamische kleuren", "Cores dinâmicas", "Dynamiczne kolory"),
("dynamic_color_desc", "Use colors from your wallpaper (Material You)", "Farben aus deinem Hintergrundbild verwenden (Material You)", "Usar los colores de tu fondo de pantalla (Material You)", "Utiliser les couleurs de ton fond d'écran (Material You)", "Usa i colori dello sfondo (Material You)", "Kleuren van je achtergrond gebruiken (Material You)", "Usar as cores do seu papel de parede (Material You)", "Użyj kolorów z tapety (Material You)"),
("amoled", "Pure black", "Reines Schwarz", "Negro puro", "Noir pur", "Nero puro", "Puur zwart", "Preto puro", "Czysta czerń"),
("amoled_desc", "True black background in dark mode (saves battery on OLED)", "Echt schwarzer Hintergrund im dunklen Modus (spart Akku bei OLED)", "Fondo negro real en modo oscuro (ahorra batería en OLED)", "Fond vraiment noir en mode sombre (économise la batterie sur OLED)", "Sfondo nero in modalità scura (risparmia batteria su OLED)", "Echt zwarte achtergrond in donkere modus (spaart batterij bij OLED)", "Fundo preto real no modo escuro (economiza bateria em OLED)", "Prawdziwie czarne tło w trybie ciemnym (oszczędza baterię na OLED)"),
("language", "Language", "Sprache", "Idioma", "Langue", "Lingua", "Taal", "Idioma", "Język"),
("language_system", "System language (default)", "Systemsprache (Standard)", "Idioma del sistema (predeterminado)", "Langue du système (par défaut)", "Lingua di sistema (predefinita)", "Systeemtaal (standaard)", "Idioma do sistema (padrão)", "Język systemu (domyślny)"),
("tasks", "Tasks", "Aufgaben", "Tareas", "Tâches", "Attività", "Taken", "Tarefas", "Zadania"),
("default_time", "Default time for dates", "Standard-Uhrzeit für Termine", "Hora predeterminada para fechas", "Heure par défaut des dates", "Ora predefinita per le date", "Standaardtijd voor datums", "Horário padrão para datas", "Domyślna godzina terminów"),
("notifications", "Notifications", "Benachrichtigungen", "Notificaciones", "Notifications", "Notifiche", "Meldingen", "Notificações", "Powiadomienia"),
("reminder_notifications", "Reminder notifications", "Erinnerungen anzeigen", "Notificaciones de recordatorio", "Notifications de rappel", "Notifiche promemoria", "Herinneringsmeldingen", "Notificações de lembrete", "Powiadomienia o przypomnieniach"),
("due_notifications", "Notify at due time", "Zur Fälligkeit benachrichtigen", "Avisar al vencer", "Notifier à l'échéance", "Notifica alla scadenza", "Melden op vervaltijd", "Notificar no prazo", "Powiadom w terminie"),
("due_notifications_desc", "For tasks with a due date but without reminders", "Für Aufgaben mit Fälligkeit, aber ohne Erinnerung", "Para tareas con fecha pero sin recordatorios", "Pour les tâches avec échéance mais sans rappel", "Per attività con scadenza ma senza promemoria", "Voor taken met een vervaldatum maar zonder herinnering", "Para tarefas com prazo mas sem lembretes", "Dla zadań z terminem, ale bez przypomnień"),
("exact_alarms", "Allow exact reminders", "Exakte Erinnerungen erlauben", "Permitir recordatorios exactos", "Autoriser les rappels exacts", "Consenti promemoria esatti", "Exacte herinneringen toestaan", "Permitir lembretes exatos", "Zezwól na dokładne przypomnienia"),
("exact_alarms_desc", "Without this permission Android may deliver reminders a few minutes late. Tap to allow.", "Ohne diese Berechtigung kann Android Erinnerungen ein paar Minuten verzögern. Zum Erlauben tippen.", "Sin este permiso, Android puede retrasar los recordatorios unos minutos. Toca para permitir.", "Sans cette autorisation, Android peut retarder les rappels de quelques minutes. Touche pour autoriser.", "Senza questo permesso Android può ritardare i promemoria di alcuni minuti. Tocca per consentire.", "Zonder deze toestemming kan Android herinneringen een paar minuten vertragen. Tik om toe te staan.", "Sem esta permissão, o Android pode atrasar os lembretes alguns minutos. Toque para permitir.", "Bez tego uprawnienia Android może opóźniać przypomnienia o kilka minut. Dotknij, aby zezwolić."),
("sync", "Synchronization", "Synchronisierung", "Sincronización", "Synchronisation", "Sincronizzazione", "Synchronisatie", "Sincronização", "Synchronizacja"),
("sync_interval", "Background sync", "Hintergrund-Sync", "Sincronización en segundo plano", "Synchronisation en arrière-plan", "Sincronizzazione in background", "Achtergrondsynchronisatie", "Sincronização em segundo plano", "Synchronizacja w tle"),
("every_n_minutes", "Every %d minutes", "Alle %d Minuten", "Cada %d minutos", "Toutes les %d minutes", "Ogni %d minuti", "Elke %d minuten", "A cada %d minutos", "Co %d minut"),
("sync_now", "Sync now", "Jetzt synchronisieren", "Sincronizar ahora", "Synchroniser maintenant", "Sincronizza ora", "Nu synchroniseren", "Sincronizar agora", "Synchronizuj teraz"),
("syncing", "Syncing…", "Synchronisiere…", "Sincronizando…", "Synchronisation…", "Sincronizzazione…", "Synchroniseren…", "Sincronizando…", "Synchronizowanie…"),
("last_sync", "Last sync: %s", "Letzter Sync: %s", "Última sincronización: %s", "Dernière synchro : %s", "Ultima sincronizzazione: %s", "Laatste synchronisatie: %s", "Última sincronização: %s", "Ostatnia synchronizacja: %s"),
("sync_rejected", "The server refused the change to “%1$s”: %2$s", "Der Server hat die Änderung an „%1$s“ abgelehnt: %2$s", "El servidor rechazó el cambio en «%1$s»: %2$s", "Le serveur a refusé la modification de « %1$s » : %2$s", "Il server ha rifiutato la modifica a «%1$s»: %2$s", "De server heeft de wijziging van ‘%1$s’ geweigerd: %2$s", "O servidor recusou a alteração em “%1$s”: %2$s", "Serwer odrzucił zmianę w „%1$s”: %2$s"),
("sync_rejected_more", "The server refused changes to “%1$s” and %2$d more: %3$s", "Der Server hat Änderungen an „%1$s“ und %2$d weiteren abgelehnt: %3$s", "El servidor rechazó cambios en «%1$s» y %2$d más: %3$s", "Le serveur a refusé des modifications de « %1$s » et %2$d autres : %3$s", "Il server ha rifiutato modifiche a «%1$s» e altre %2$d: %3$s", "De server heeft wijzigingen van ‘%1$s’ en %2$d andere geweigerd: %3$s", "O servidor recusou alterações em “%1$s” e mais %2$d: %3$s", "Serwer odrzucił zmiany w „%1$s” i %2$d innych: %3$s"),
("never_synced", "Not synced yet", "Noch nicht synchronisiert", "Aún no sincronizado", "Pas encore synchronisé", "Non ancora sincronizzato", "Nog niet gesynchroniseerd", "Ainda não sincronizado", "Jeszcze nie zsynchronizowano"),
("pending_changes", "%d changes waiting to be uploaded", "%d Änderungen warten auf Upload", "%d cambios pendientes de subir", "%d modifications en attente d'envoi", "%d modifiche in attesa di caricamento", "%d wijzigingen wachten op upload", "%d alterações aguardando envio", "%d zmian czeka na wysłanie"),
("about", "About", "Über", "Acerca de", "À propos", "Informazioni", "Over", "Sobre", "O aplikacji"),
("version_by", "Version %s · by Marvin Ramm", "Version %s · von Marvin Ramm", "Versión %s · de Marvin Ramm", "Version %s · par Marvin Ramm", "Versione %s · di Marvin Ramm", "Versie %s · door Marvin Ramm", "Versão %s · por Marvin Ramm", "Wersja %s · autor: Marvin Ramm"),
("source_code", "Source code", "Quellcode", "Código fuente", "Code source", "Codice sorgente", "Broncode", "Código-fonte", "Kod źródłowy"),
("license", "License", "Lizenz", "Licencia", "Licence", "Licenza", "Licentie", "Licença", "Licencja"),
("license_desc", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm", "Apache License 2.0 – © Marvin Ramm"),
("widgets", "Widgets", "Widgets", "Widgets", "Widgets", "Widget", "Widgets", "Widgets", "Widżety"),
("widgets_desc", "Long-press your home screen → Widgets → Taskunja: task list, counter and “New task” button.", "Startbildschirm lange drücken → Widgets → Taskunja: Aufgabenliste, Zähler und „Neue Aufgabe“-Button.", "Mantén pulsada la pantalla de inicio → Widgets → Taskunja: lista de tareas, contador y botón «Nueva tarea».", "Appui long sur l'écran d'accueil → Widgets → Taskunja : liste de tâches, compteur et bouton « Nouvelle tâche ».", "Tieni premuto sulla schermata Home → Widget → Taskunja: elenco attività, contatore e pulsante «Nuova attività».", "Houd je startscherm ingedrukt → Widgets → Taskunja: takenlijst, teller en knop ‘Nieuwe taak’.", "Mantenha pressionada a tela inicial → Widgets → Taskunja: lista de tarefas, contador e botão “Nova tarefa”.", "Przytrzymaj ekran główny → Widżety → Taskunja: lista zadań, licznik i przycisk „Nowe zadanie”."),
("not_affiliated", "Taskunja is an independent project and not affiliated with the Vikunja project.", "Taskunja ist ein unabhängiges Projekt und gehört nicht zum Vikunja-Projekt.", "Taskunja es un proyecto independiente y no está afiliado al proyecto Vikunja.", "Taskunja est un projet indépendant, sans lien avec le projet Vikunja.", "Taskunja è un progetto indipendente e non è affiliato al progetto Vikunja.", "Taskunja is een onafhankelijk project en niet verbonden aan het Vikunja-project.", "Taskunja é um projeto independente e não é afiliado ao projeto Vikunja.", "Taskunja to niezależny projekt, niepowiązany z projektem Vikunja."),
("logout", "Sign out", "Abmelden", "Cerrar sesión", "Se déconnecter", "Esci", "Uitloggen", "Sair", "Wyloguj"),
("logout_confirm", "All local data will be removed from this device.", "Alle lokalen Daten werden von diesem Gerät entfernt.", "Se eliminarán todos los datos locales de este dispositivo.", "Toutes les données locales seront supprimées de cet appareil.", "Tutti i dati locali verranno rimossi da questo dispositivo.", "Alle lokale gegevens worden van dit apparaat verwijderd.", "Todos os dados locais serão removidos deste dispositivo.", "Wszystkie dane lokalne zostaną usunięte z tego urządzenia."),
("logout_confirm_pending", "%d changes have not been uploaded yet and will be lost. Sign out anyway?", "%d Änderungen sind noch nicht hochgeladen und gehen verloren. Trotzdem abmelden?", "%d cambios aún no se han subido y se perderán. ¿Cerrar sesión de todos modos?", "%d modifications n'ont pas encore été envoyées et seront perdues. Se déconnecter quand même ?", "%d modifiche non sono ancora state caricate e andranno perse. Uscire comunque?", "%d wijzigingen zijn nog niet geüpload en gaan verloren. Toch uitloggen?", "%d alterações ainda não foram enviadas e serão perdidas. Sair mesmo assim?", "%d zmian nie zostało jeszcze wysłanych i zostanie utraconych. Wylogować mimo to?"),

("channel_reminders", "Reminders", "Erinnerungen", "Recordatorios", "Rappels", "Promemoria", "Herinneringen", "Lembretes", "Przypomnienia"),
("channel_reminders_desc", "Task reminders and due dates", "Erinnerungen und Fälligkeiten von Aufgaben", "Recordatorios y vencimientos de tareas", "Rappels et échéances des tâches", "Promemoria e scadenze delle attività", "Herinneringen en vervaldatums van taken", "Lembretes e prazos de tarefas", "Przypomnienia i terminy zadań"),
("action_done", "Done", "Erledigt", "Hecha", "Terminé", "Fatto", "Klaar", "Concluir", "Zrobione"),
("action_snooze_15", "15 min", "15 Min.", "15 min", "15 min", "15 min", "15 min", "15 min", "15 min"),
("action_snooze_60", "1 hour", "1 Std.", "1 hora", "1 heure", "1 ora", "1 uur", "1 hora", "1 godz."),

("widget_task_list", "Task list", "Aufgabenliste", "Lista de tareas", "Liste de tâches", "Elenco attività", "Takenlijst", "Lista de tarefas", "Lista zadań"),
("widget_task_list_desc", "Tasks with checkboxes – today, upcoming, favorites, a project or a label", "Aufgaben zum Abhaken – Heute, Demnächst, Favoriten, ein Projekt oder ein Label", "Tareas con casillas: hoy, próximas, favoritos, un proyecto o una etiqueta", "Tâches à cocher – aujourd'hui, à venir, favoris, un projet ou une étiquette", "Attività da spuntare: oggi, in arrivo, preferiti, un progetto o un'etichetta", "Taken om af te vinken – vandaag, binnenkort, favorieten, een project of een label", "Tarefas com caixas de seleção – hoje, próximas, favoritos, um projeto ou uma etiqueta", "Zadania do odhaczania – dziś, nadchodzące, ulubione, projekt lub etykieta"),
("widget_count", "Task counter", "Aufgabenzähler", "Contador de tareas", "Compteur de tâches", "Contatore attività", "Takenteller", "Contador de tarefas", "Licznik zadań"),
("widget_count_desc", "How many tasks are due today", "Wie viele Aufgaben heute fällig sind", "Cuántas tareas vencen hoy", "Combien de tâches sont dues aujourd'hui", "Quante attività scadono oggi", "Hoeveel taken vandaag vervallen", "Quantas tarefas vencem hoje", "Ile zadań ma dziś termin"),
("widget_quick_add", "New task button", "„Neue Aufgabe“-Button", "Botón «Nueva tarea»", "Bouton « Nouvelle tâche »", "Pulsante «Nuova attività»", "Knop ‘Nieuwe taak’", "Botão “Nova tarefa”", "Przycisk „Nowe zadanie”"),
("widget_quick_add_desc", "Add a task with one tap", "Aufgabe mit einem Tipp anlegen", "Añade una tarea con un toque", "Ajoute une tâche en un geste", "Aggiungi un'attività con un tocco", "Voeg een taak toe met één tik", "Adicione uma tarefa com um toque", "Dodaj zadanie jednym dotknięciem"),
("widget_choose_list", "Choose list for widget", "Liste für das Widget wählen", "Elegir lista para el widget", "Choisir la liste du widget", "Scegli l'elenco per il widget", "Lijst voor widget kiezen", "Escolher lista para o widget", "Wybierz listę dla widżetu"),
("widget_settings", "Widget settings", "Widget-Einstellungen", "Ajustes del widget", "Paramètres du widget", "Impostazioni widget", "Widgetinstellingen", "Configurações do widget", "Ustawienia widżetu"),
("widget_list", "List", "Liste", "Lista", "Liste", "Elenco", "Lijst", "Lista", "Lista"),
("widget_tasks", "Which tasks", "Welche Aufgaben", "Qué tareas", "Quelles tâches", "Quali attività", "Welke taken", "Quais tarefas", "Które zadania"),
("widget_include_no_date", "Show tasks without due date", "Aufgaben ohne Fälligkeit anzeigen", "Mostrar tareas sin fecha", "Afficher les tâches sans échéance", "Mostra attività senza scadenza", "Taken zonder vervaldatum tonen", "Mostrar tarefas sem prazo", "Pokaż zadania bez terminu"),
("widget_include_no_date_desc", "Also lists tasks that have no due date", "Zeigt zusätzlich Aufgaben, die kein Datum haben", "También muestra las tareas sin fecha de vencimiento", "Affiche aussi les tâches sans date d'échéance", "Mostra anche le attività senza data di scadenza", "Toont ook taken zonder vervaldatum", "Também lista tarefas sem data de prazo", "Pokazuje też zadania bez terminu"),
("widget_min_priority", "Minimum priority", "Mindestpriorität", "Prioridad mínima", "Priorité minimale", "Priorità minima", "Minimale prioriteit", "Prioridade mínima", "Minimalny priorytet"),
("widget_priority_all", "All", "Alle", "Todas", "Toutes", "Tutte", "Alle", "Todas", "Wszystkie"),
("widget_priority_medium_up", "Medium and up", "Ab mittel", "Media o más", "Moyenne et plus", "Media o superiore", "Gemiddeld en hoger", "Média ou mais", "Średni i wyżej"),
("widget_priority_high_up", "High and up", "Ab hoch", "Alta o más", "Haute et plus", "Alta o superiore", "Hoog en hoger", "Alta ou mais", "Wysoki i wyżej"),
("widget_priority_urgent_up", "Urgent only", "Nur dringend", "Solo urgentes", "Urgentes seulement", "Solo urgenti", "Alleen dringend", "Somente urgentes", "Tylko pilne"),
("widget_appearance", "Appearance", "Aussehen", "Apariencia", "Apparence", "Aspetto", "Uiterlijk", "Aparência", "Wygląd"),
("widget_custom_title", "Custom title (optional)", "Eigener Titel (optional)", "Título personalizado (opcional)", "Titre personnalisé (facultatif)", "Titolo personalizzato (facoltativo)", "Eigen titel (optioneel)", "Título personalizado (opcional)", "Własny tytuł (opcjonalnie)"),
("widget_show_date", "Show due date", "Fälligkeit anzeigen", "Mostrar fecha", "Afficher l'échéance", "Mostra scadenza", "Vervaldatum tonen", "Mostrar prazo", "Pokaż termin"),
("widget_show_project", "Show project", "Projekt anzeigen", "Mostrar proyecto", "Afficher le projet", "Mostra progetto", "Project tonen", "Mostrar projeto", "Pokaż projekt"),
("widget_show_labels", "Show labels", "Labels anzeigen", "Mostrar etiquetas", "Afficher les étiquettes", "Mostra etichette", "Labels tonen", "Mostrar etiquetas", "Pokaż etykiety"),
("widget_compact", "Compact", "Kompakt", "Compacto", "Compact", "Compatto", "Compact", "Compacto", "Kompaktowy"),
("widget_compact_desc", "One line per task – fits more tasks", "Eine Zeile pro Aufgabe – passt mehr drauf", "Una línea por tarea: caben más tareas", "Une ligne par tâche – plus de tâches visibles", "Una riga per attività: ne entrano di più", "Eén regel per taak – er past meer op", "Uma linha por tarefa – cabem mais tarefas", "Jedna linia na zadanie – zmieści się więcej"),
("widget_opacity", "Background opacity", "Hintergrund-Deckkraft", "Opacidad del fondo", "Opacité du fond", "Opacità sfondo", "Achtergronddekking", "Opacidade do fundo", "Krycie tła"),
("widget_projects", "Projects shown", "Angezeigte Projekte", "Proyectos mostrados", "Projets affichés", "Progetti mostrati", "Getoonde projecten", "Projetos exibidos", "Pokazywane projekty"),
("widget_projects_all", "All projects", "Alle Projekte", "Todos los proyectos", "Tous les projets", "Tutti i progetti", "Alle projecten", "Todos os projetos", "Wszystkie projekty"),
("widget_projects_desc", "Only tasks from the checked projects – a project includes its subprojects when you tick it", "Nur Aufgaben aus den angehakten Projekten – beim Anhaken werden Unterprojekte mit ausgewählt", "Solo tareas de los proyectos marcados; al marcar uno se incluyen sus subproyectos", "Seulement les tâches des projets cochés – cocher un projet inclut ses sous-projets", "Solo attività dei progetti selezionati: selezionando un progetto si includono i sottoprogetti", "Alleen taken uit de aangevinkte projecten – aanvinken neemt subprojecten mee", "Somente tarefas dos projetos marcados – marcar um projeto inclui os subprojetos", "Tylko zadania z zaznaczonych projektów – zaznaczenie obejmuje podprojekty"),
("widget_style", "Design", "Design", "Diseño", "Style", "Stile", "Ontwerp", "Estilo", "Wygląd"),
("widget_style_system", "Standard", "Standard", "Estándar", "Standard", "Standard", "Standaard", "Padrão", "Standardowy"),
("widget_style_tinted", "Colorful", "Farbig", "Color", "Coloré", "Colorato", "Kleurrijk", "Colorido", "Kolorowy"),
("widget_style_contrast", "Contrast", "Kontrast", "Contraste", "Contraste", "Contrasto", "Contrast", "Contraste", "Kontrast"),
("widget_style_light", "Light", "Hell", "Claro", "Clair", "Chiaro", "Licht", "Claro", "Jasny"),
("widget_style_black", "Black", "Schwarz", "Negro", "Noir", "Nero", "Zwart", "Preto", "Czarny"),
("widget_style_gradient", "Gradient", "Verlauf", "Degradado", "Dégradé", "Sfumato", "Verloop", "Gradiente", "Gradient"),
("widget_text_size", "Text size", "Schriftgröße", "Tamaño de texto", "Taille du texte", "Dimensione testo", "Tekstgrootte", "Tamanho do texto", "Rozmiar tekstu"),
("widget_text_small", "Small", "Klein", "Pequeño", "Petit", "Piccolo", "Klein", "Pequeno", "Mały"),
("widget_text_normal", "Normal", "Normal", "Normal", "Normal", "Normale", "Normaal", "Normal", "Normalny"),
("widget_text_large", "Large", "Groß", "Grande", "Grand", "Grande", "Groot", "Grande", "Duży"),
("widget_show_header", "Show header", "Kopfzeile anzeigen", "Mostrar encabezado", "Afficher l'en-tête", "Mostra intestazione", "Koptekst tonen", "Mostrar cabeçalho", "Pokaż nagłówek"),
("widget_show_header_desc", "Title, number of tasks and + button", "Titel, Anzahl und Plus-Button", "Título, número de tareas y botón +", "Titre, nombre de tâches et bouton +", "Titolo, numero di attività e pulsante +", "Titel, aantal taken en +-knop", "Título, número de tarefas e botão +", "Tytuł, liczba zadań i przycisk +"),
("widget_show_priority", "Show priority marks", "Prioritäts-Ausrufezeichen anzeigen", "Mostrar marcas de prioridad", "Afficher les marques de priorité", "Mostra segni di priorità", "Prioriteitstekens tonen", "Mostrar marcas de prioridade", "Pokaż znaczniki priorytetu"),
("widget_show_priority_desc", "! for high and ‼ for urgent tasks", "! bei hoher und ‼ bei dringender Priorität", "! para alta y ‼ para urgente", "! pour haute et ‼ pour urgente", "! per alta e ‼ per urgente", "! voor hoog en ‼ voor dringend", "! para alta e ‼ para urgente", "! dla wysokiego i ‼ dla pilnego"),
("updates", "Updates", "Updates", "Actualizaciones", "Mises à jour", "Aggiornamenti", "Updates", "Atualizações", "Aktualizacje"),
("update_installed_version", "Installed version: %s", "Installierte Version: %s", "Versión instalada: %s", "Version installée : %s", "Versione installata: %s", "Geïnstalleerde versie: %s", "Versão instalada: %s", "Zainstalowana wersja: %s"),
("update_check", "Check for updates", "Nach Updates suchen", "Buscar actualizaciones", "Rechercher des mises à jour", "Cerca aggiornamenti", "Naar updates zoeken", "Verificar atualizações", "Sprawdź aktualizacje"),
("update_checking", "Checking…", "Wird geprüft…", "Comprobando…", "Vérification…", "Verifica…", "Controleren…", "Verificando…", "Sprawdzanie…"),
("update_up_to_date", "Taskunja is up to date", "Taskunja ist aktuell", "Taskunja está actualizada", "Taskunja est à jour", "Taskunja è aggiornata", "Taskunja is up-to-date", "O Taskunja está atualizado", "Taskunja jest aktualna"),
("update_auto", "Look for updates after start", "Nach dem Start nach Updates suchen", "Buscar actualizaciones al iniciar", "Rechercher les mises à jour au démarrage", "Cerca aggiornamenti all'avvio", "Na het starten naar updates zoeken", "Procurar atualizações ao iniciar", "Szukaj aktualizacji po uruchomieniu"),
("update_auto_desc", "One notification per new version on GitHub", "Eine Benachrichtigung pro neuer Version auf GitHub", "Una notificación por cada versión nueva en GitHub", "Une notification par nouvelle version sur GitHub", "Una notifica per ogni nuova versione su GitHub", "Eén melding per nieuwe versie op GitHub", "Uma notificação por nova versão no GitHub", "Jedno powiadomienie na każdą nową wersję w GitHub"),
("sounds", "Sound & vibration", "Ton & Vibration", "Sonido y vibración", "Son et vibration", "Suono e vibrazione", "Geluid en trillen", "Som e vibração", "Dźwięk i wibracje"),
("done_sound", "Sound when completing", "Ton beim Abschließen", "Sonido al completar", "Son à la fin d'une tâche", "Suono al completamento", "Geluid bij afvinken", "Som ao concluir", "Dźwięk po ukończeniu"),
("done_sound_desc", "Plays a short sound when a task is done", "Spielt einen kurzen Ton, wenn eine Aufgabe erledigt ist", "Reproduce un sonido corto al completar una tarea", "Joue un son court quand une tâche est terminée", "Riproduce un breve suono quando un'attività è completata", "Speelt een kort geluid af als een taak klaar is", "Toca um som curto ao concluir uma tarefa", "Odtwarza krótki dźwięk po ukończeniu zadania"),
("done_tone", "Sound", "Ton", "Sonido", "Son", "Suono", "Geluid", "Som", "Dźwięk"),
("done_vibrate", "Vibrate when completing", "Vibration beim Abschließen", "Vibrar al completar", "Vibrer à la fin d'une tâche", "Vibrazione al completamento", "Trillen bij afvinken", "Vibrar ao concluir", "Wibracja po ukończeniu"),
("done_vibrate_desc", "Short vibration when a task is done", "Kurze Vibration, wenn eine Aufgabe erledigt ist", "Vibración corta al completar una tarea", "Courte vibration quand une tâche est terminée", "Breve vibrazione quando un'attività è completata", "Korte trilling als een taak klaar is", "Vibração curta ao concluir uma tarefa", "Krótka wibracja po ukończeniu zadania"),
("tone_chime", "Chime", "Klang", "Campanilla", "Carillon", "Rintocco", "Klokje", "Sino", "Dzwonek"),
("tone_pop", "Pop", "Plopp", "Pop", "Pop", "Pop", "Plop", "Pop", "Pyk"),
("tone_bell", "Bell", "Glocke", "Campana", "Cloche", "Campana", "Bel", "Campainha", "Dzwon"),
("tone_success", "Success", "Erfolg", "Éxito", "Succès", "Successo", "Succes", "Sucesso", "Sukces"),
("widget_open_today", "open today", "heute offen", "pendientes hoy", "à faire aujourd'hui", "aperte oggi", "open vandaag", "abertas hoje", "otwarte dziś"),
("widget_overdue_count", "%d overdue", "%d überfällig", "%d vencidas", "%d en retard", "%d scadute", "%d te laat", "%d atrasadas", "%d zaległych"),
("all_done", "All done 🎉", "Alles erledigt 🎉", "Todo hecho 🎉", "Tout est fait 🎉", "Tutto fatto 🎉", "Alles klaar 🎉", "Tudo pronto 🎉", "Wszystko zrobione 🎉"),
("list_today", "Today", "Heute", "Hoy", "Aujourd'hui", "Oggi", "Vandaag", "Hoje", "Dziś"),
("list_next_7_days", "Next 7 days", "Nächste 7 Tage", "Próximos 7 días", "7 prochains jours", "Prossimi 7 giorni", "Komende 7 dagen", "Próximos 7 dias", "Następne 7 dni"),
("list_all", "All tasks", "Alle Aufgaben", "Todas las tareas", "Toutes les tâches", "Tutte le attività", "Alle taken", "Todas as tarefas", "Wszystkie zadania"),
("list_favorites", "Favorites", "Favoriten", "Favoritos", "Favoris", "Preferiti", "Favorieten", "Favoritos", "Ulubione"),
("list_no_date", "Without date", "Ohne Datum", "Sin fecha", "Sans date", "Senza data", "Zonder datum", "Sem data", "Bez daty"),
("list_project", "Project", "Projekt", "Proyecto", "Projet", "Progetto", "Project", "Projeto", "Projekt"),

("tile_label", "New task", "Neue Aufgabe", "Nueva tarea", "Nouvelle tâche", "Nuova attività", "Nieuwe taak", "Nova tarefa", "Nowe zadanie"),
("shortcut_new_task", "New task", "Neue Aufgabe", "Nueva tarea", "Nouvelle tâche", "Nuova attività", "Nieuwe taak", "Nova tarefa", "Nowe zadanie"),
("shortcut_today", "Today", "Heute", "Hoy", "Aujourd'hui", "Oggi", "Vandaag", "Hoje", "Dziś"),
("shortcut_upcoming", "Upcoming", "Demnächst", "Próximas", "À venir", "In arrivo", "Binnenkort", "Próximas", "Nadchodzące"),
("shortcut_search", "Search", "Suche", "Buscar", "Recherche", "Cerca", "Zoeken", "Buscar", "Szukaj"),
# Project context menu (long press / right click)
("project_favorite_add", "Add to favorites", "Zu Favoriten hinzufügen", "Añadir a favoritos", "Ajouter aux favoris", "Aggiungi ai preferiti", "Toevoegen aan favorieten", "Adicionar aos favoritos", "Dodaj do ulubionych"),
("project_favorite_remove", "Remove from favorites", "Aus Favoriten entfernen", "Quitar de favoritos", "Retirer des favoris", "Rimuovi dai preferiti", "Verwijderen uit favorieten", "Remover dos favoritos", "Usuń z ulubionych"),
("project_edit", "Edit project", "Projekt bearbeiten", "Editar proyecto", "Modifier le projet", "Modifica progetto", "Project bewerken", "Editar projeto", "Edytuj projekt"),
("project_archive", "Archive", "Archivieren", "Archivar", "Archiver", "Archivia", "Archiveren", "Arquivar", "Archiwizuj"),
("project_archived", "Project archived", "Projekt archiviert", "Proyecto archivado", "Projet archivé", "Progetto archiviato", "Project gearchiveerd", "Projeto arquivado", "Projekt zarchiwizowany"),
("project_delete_title", "Delete project?", "Projekt löschen?", "¿Eliminar proyecto?", "Supprimer le projet ?", "Eliminare il progetto?", "Project verwijderen?", "Excluir projeto?", "Usunąć projekt?"),
("project_delete_text", "“%s” and all of its tasks will be deleted on the server as well.", "„%s“ und alle Aufgaben darin werden auch auf dem Server gelöscht.", "«%s» y todas sus tareas también se eliminarán en el servidor.", "« %s » et toutes ses tâches seront aussi supprimés sur le serveur.", "«%s» e tutte le sue attività verranno eliminati anche sul server.", "‘%s’ en alle taken erin worden ook op de server verwijderd.", "“%s” e todas as suas tarefas também serão excluídos no servidor.", "„%s” i wszystkie jego zadania zostaną usunięte także na serwerze."),
("project_deleted", "Project deleted", "Projekt gelöscht", "Proyecto eliminado", "Projet supprimé", "Progetto eliminato", "Project verwijderd", "Projeto excluído", "Projekt usunięty"),
("project_saved", "Project saved", "Projekt gespeichert", "Proyecto guardado", "Projet enregistré", "Progetto salvato", "Project opgeslagen", "Projeto salvo", "Projekt zapisany"),

# App updates
("channel_updates", "Updates", "Updates", "Actualizaciones", "Mises à jour", "Aggiornamenti", "Updates", "Atualizações", "Aktualizacje"),
("update_available_title", "Update available", "Update verfügbar", "Actualización disponible", "Mise à jour disponible", "Aggiornamento disponibile", "Update beschikbaar", "Atualização disponível", "Dostępna aktualizacja"),
("update_available_text", "Taskunja %s is available – download and install it now.", "Taskunja %s ist da – jetzt herunterladen und installieren.", "Taskunja %s ya está disponible: descárgala e instálala ahora.", "Taskunja %s est disponible – télécharge-la et installe-la maintenant.", "Taskunja %s è disponibile: scaricala e installala ora.", "Taskunja %s is beschikbaar – nu downloaden en installeren.", "O Taskunja %s está disponível – baixe e instale agora.", "Taskunja %s jest dostępna – pobierz i zainstaluj teraz."),
("update_install", "Install now", "Jetzt installieren", "Instalar ahora", "Installer maintenant", "Installa ora", "Nu installeren", "Instalar agora", "Zainstaluj teraz"),
("update_downloading", "Downloading Taskunja %s…", "Taskunja %s wird heruntergeladen…", "Descargando Taskunja %s…", "Téléchargement de Taskunja %s…", "Download di Taskunja %s…", "Taskunja %s wordt gedownload…", "Baixando o Taskunja %s…", "Pobieranie Taskunja %s…"),
("update_ready", "Taskunja %s downloaded – tap to install", "Taskunja %s heruntergeladen – zum Installieren tippen", "Taskunja %s descargada: toca para instalar", "Taskunja %s téléchargée – touche pour installer", "Taskunja %s scaricata: tocca per installare", "Taskunja %s gedownload – tik om te installeren", "Taskunja %s baixado – toque para instalar", "Pobrano Taskunja %s – dotknij, aby zainstalować"),
("update_failed", "Update failed: %s", "Update fehlgeschlagen: %s", "Error al actualizar: %s", "Échec de la mise à jour : %s", "Aggiornamento non riuscito: %s", "Update mislukt: %s", "Falha na atualização: %s", "Aktualizacja nie powiodła się: %s"),
("open_source_licenses", "Open-source licenses", "Open-Source-Lizenzen", "Licencias de código abierto", "Licences open source", "Licenze open source", "Opensourcelicenties", "Licenças de código aberto", "Licencje open source"),
]

# Plurals: key -> lang -> {quantity: text}
PLURALS = {
    "today_summary": {
        "en": {"one": "%d task today", "other": "%d tasks today"},
        "de": {"one": "%d Aufgabe heute", "other": "%d Aufgaben heute"},
        "es": {"one": "%d tarea hoy", "many": "%d tareas hoy", "other": "%d tareas hoy"},
        "fr": {"one": "%d tâche aujourd'hui", "many": "%d tâches aujourd'hui", "other": "%d tâches aujourd'hui"},
        "it": {"one": "%d attività oggi", "many": "%d attività oggi", "other": "%d attività oggi"},
        "nl": {"one": "%d taak vandaag", "other": "%d taken vandaag"},
        "pt-BR": {"one": "%d tarefa hoje", "many": "%d tarefas hoje", "other": "%d tarefas hoje"},
        "pl": {"one": "%d zadanie na dziś", "few": "%d zadania na dziś", "many": "%d zadań na dziś", "other": "%d zadania na dziś"},
    },
    "overdue_summary": {
        "en": {"one": "%d overdue", "other": "%d overdue"},
        "de": {"one": "%d überfällig", "other": "%d überfällig"},
        "es": {"one": "%d vencida", "many": "%d vencidas", "other": "%d vencidas"},
        "fr": {"one": "%d en retard", "many": "%d en retard", "other": "%d en retard"},
        "it": {"one": "%d scaduta", "many": "%d scadute", "other": "%d scadute"},
        "nl": {"one": "%d te laat", "other": "%d te laat"},
        "pt-BR": {"one": "%d atrasada", "many": "%d atrasadas", "other": "%d atrasadas"},
        "pl": {"one": "%d zaległe", "few": "%d zaległe", "many": "%d zaległych", "other": "%d zaległego"},
    },
}


def esc(text: str) -> str:
    t = text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    t = t.replace("\\", "\\\\").replace("'", "\\'").replace('"', '\\"').replace("\n", "\\n")
    if t.startswith("@") or t.startswith("?"):
        t = "\\" + t
    return t


def main():
    root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "app", "src", "main", "res")
    for i, lang in enumerate(LANGS):
        lines = ['<?xml version="1.0" encoding="utf-8"?>',
                 "<!-- Generated by tools/strings.py – edit translations there. -->",
                 "<resources>"]
        if lang == "en":
            lines.append('    <string name="app_name" translatable="false">Taskunja</string>')
        for row in S:
            key, text = row[0], row[1 + i]
            assert len(row) == 1 + len(LANGS), key
            lines.append(f'    <string name="{key}">{esc(text)}</string>')
        for key, per_lang in PLURALS.items():
            lines.append(f'    <plurals name="{key}">')
            for q, text in per_lang[lang].items():
                lines.append(f'        <item quantity="{q}">{esc(text)}</item>')
            lines.append("    </plurals>")
        lines.append("</resources>")
        out = os.path.join(root, FOLDER[lang], "strings.xml")
        os.makedirs(os.path.dirname(out), exist_ok=True)
        with open(out, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(lines) + "\n")
        print("wrote", os.path.relpath(out, os.path.join(root, "..", "..", "..", "..")))
    write_windows()
    write_linux()


# ---------------------------------------------------------------------------------------------
# Windows app (.resw). Shares all keys above plus these Windows specific texts.
# ---------------------------------------------------------------------------------------------
WIN = [
("win_tray_open", "Open Taskunja", "Taskunja öffnen", "Abrir Taskunja", "Ouvrir Taskunja", "Apri Taskunja", "Taskunja openen", "Abrir Taskunja", "Otwórz Taskunja"),
("win_tray_exit", "Exit", "Beenden", "Salir", "Quitter", "Esci", "Afsluiten", "Sair", "Zakończ"),
("win_still_running", "Taskunja keeps running in the notification area so reminders arrive on time.", "Taskunja läuft im Infobereich weiter, damit Erinnerungen pünktlich kommen.", "Taskunja sigue en el área de notificación para que los recordatorios lleguen a tiempo.", "Taskunja reste dans la zone de notification pour que les rappels arrivent à temps.", "Taskunja resta nell'area di notifica così i promemoria arrivano in tempo.", "Taskunja blijft in het systeemvak draaien zodat herinneringen op tijd komen.", "O Taskunja continua na área de notificação para que os lembretes cheguem na hora.", "Taskunja działa dalej w zasobniku, aby przypomnienia przychodziły na czas."),
("win_close_to_tray", "Keep running in the notification area", "Im Infobereich weiterlaufen", "Seguir en el área de notificación", "Rester dans la zone de notification", "Resta nell'area di notifica", "In het systeemvak blijven draaien", "Continuar na área de notificação", "Działaj dalej w zasobniku"),
("win_close_to_tray_desc", "Closing the window hides it; reminders keep working", "Schließen versteckt das Fenster; Erinnerungen funktionieren weiter", "Cerrar oculta la ventana; los recordatorios siguen funcionando", "Fermer masque la fenêtre ; les rappels continuent de fonctionner", "Chiudere nasconde la finestra; i promemoria continuano a funzionare", "Sluiten verbergt het venster; herinneringen blijven werken", "Fechar oculta a janela; os lembretes continuam funcionando", "Zamknięcie ukrywa okno; przypomnienia nadal działają"),
("win_autostart", "Start with Windows", "Mit Windows starten", "Iniciar con Windows", "Démarrer avec Windows", "Avvia con Windows", "Starten met Windows", "Iniciar com o Windows", "Uruchamiaj z systemem Windows"),
("win_autostart_desc", "Starts quietly in the notification area", "Startet unauffällig im Infobereich", "Se inicia en segundo plano en el área de notificación", "Démarre discrètement dans la zone de notification", "Si avvia silenziosamente nell'area di notifica", "Start stil in het systeemvak", "Inicia discretamente na área de notificação", "Uruchamia się po cichu w zasobniku"),
("win_hotkey", "Global shortcut Ctrl+Alt+N", "Globales Tastenkürzel Strg+Alt+N", "Atajo global Ctrl+Alt+N", "Raccourci global Ctrl+Alt+N", "Scorciatoia globale Ctrl+Alt+N", "Globale sneltoets Ctrl+Alt+N", "Atalho global Ctrl+Alt+N", "Globalny skrót Ctrl+Alt+N"),
("win_hotkey_desc", "Add a task from any app", "Aufgabe aus jeder App heraus anlegen", "Añade una tarea desde cualquier app", "Ajoute une tâche depuis n'importe quelle application", "Aggiungi un'attività da qualsiasi app", "Voeg vanuit elke app een taak toe", "Adicione uma tarefa de qualquer app", "Dodaj zadanie z dowolnej aplikacji"),
("win_backdrop", "Window material", "Fenstermaterial", "Material de la ventana", "Matériau de la fenêtre", "Materiale finestra", "Venstermateriaal", "Material da janela", "Materiał okna"),
("win_backdrop_mica", "Mica", "Mica", "Mica", "Mica", "Mica", "Mica", "Mica", "Mica"),
("win_backdrop_acrylic", "Acrylic", "Acryl", "Acrílico", "Acrylique", "Acrilico", "Acryl", "Acrílico", "Akryl"),
("win_backdrop_none", "Solid", "Einfarbig", "Sólido", "Uni", "Tinta unita", "Effen", "Sólido", "Jednolity"),
("win_select_task", "Select a task to see its details", "Wähle eine Aufgabe, um Details zu sehen", "Selecciona una tarea para ver sus detalles", "Sélectionne une tâche pour voir ses détails", "Seleziona un'attività per vederne i dettagli", "Selecteer een taak om de details te zien", "Selecione uma tarefa para ver os detalhes", "Wybierz zadanie, aby zobaczyć szczegóły"),
("win_close", "Close", "Schließen", "Cerrar", "Fermer", "Chiudi", "Sluiten", "Fechar", "Zamknij"),
("win_open", "Open", "Öffnen", "Abrir", "Ouvrir", "Apri", "Openen", "Abrir", "Otwórz"),
("win_restart_language", "The new language is used after restarting Taskunja.", "Die neue Sprache wird nach einem Neustart von Taskunja verwendet.", "El nuevo idioma se usará tras reiniciar Taskunja.", "La nouvelle langue sera utilisée après le redémarrage de Taskunja.", "La nuova lingua verrà usata dopo il riavvio di Taskunja.", "De nieuwe taal wordt gebruikt na het herstarten van Taskunja.", "O novo idioma será usado após reiniciar o Taskunja.", "Nowy język zostanie użyty po ponownym uruchomieniu Taskunja."),
("win_shortcuts", "Keyboard shortcuts", "Tastenkürzel", "Atajos de teclado", "Raccourcis clavier", "Scorciatoie da tastiera", "Sneltoetsen", "Atalhos de teclado", "Skróty klawiszowe"),
("win_shortcuts_text", "Ctrl+N new task · Ctrl+F search · F5 sync · Ctrl+1…5 views · Space done · Del delete · Ctrl+Alt+N quick add from anywhere", "Strg+N neue Aufgabe · Strg+F Suche · F5 Sync · Strg+1…5 Ansichten · Leertaste erledigt · Entf löschen · Strg+Alt+N Schnelleingabe von überall", "Ctrl+N nueva tarea · Ctrl+F buscar · F5 sincronizar · Ctrl+1…5 vistas · Espacio hecha · Supr eliminar · Ctrl+Alt+N añadir desde cualquier lugar", "Ctrl+N nouvelle tâche · Ctrl+F recherche · F5 synchro · Ctrl+1…5 vues · Espace terminé · Suppr supprimer · Ctrl+Alt+N ajout rapide partout", "Ctrl+N nuova attività · Ctrl+F cerca · F5 sincronizza · Ctrl+1…5 viste · Spazio completata · Canc elimina · Ctrl+Alt+N aggiunta rapida ovunque", "Ctrl+N nieuwe taak · Ctrl+F zoeken · F5 synchroniseren · Ctrl+1…5 weergaven · Spatie klaar · Del verwijderen · Ctrl+Alt+N snel toevoegen vanaf overal", "Ctrl+N nova tarefa · Ctrl+F buscar · F5 sincronizar · Ctrl+1…5 visões · Espaço concluir · Del excluir · Ctrl+Alt+N adição rápida de qualquer lugar", "Ctrl+N nowe zadanie · Ctrl+F szukaj · F5 synchronizuj · Ctrl+1…5 widoki · Spacja zrobione · Del usuń · Ctrl+Alt+N szybkie dodawanie z dowolnego miejsca"),
("win_about_desc", "Native, fast and lightweight Windows client for Vikunja", "Nativer, schneller und sparsamer Windows-Client für Vikunja", "Cliente de Windows nativo, rápido y ligero para Vikunja", "Client Windows natif, rapide et léger pour Vikunja", "Client Windows nativo, veloce e leggero per Vikunja", "Native, snelle en lichte Windows-client voor Vikunja", "Cliente Windows nativo, rápido e leve para o Vikunja", "Natywny, szybki i lekki klient Windows dla Vikunja"),
("win_kanban_offline", "The Kanban board needs a connection to the server.", "Das Kanban-Board braucht eine Verbindung zum Server.", "El tablero Kanban necesita conexión con el servidor.", "Le tableau Kanban nécessite une connexion au serveur.", "La bacheca Kanban richiede una connessione al server.", "Het Kanban-bord heeft een verbinding met de server nodig.", "O quadro Kanban precisa de conexão com o servidor.", "Tablica Kanban wymaga połączenia z serwerem."),
("win_offline", "No connection to the server – changes are kept and synced later.", "Keine Verbindung zum Server – Änderungen bleiben gespeichert und werden später synchronisiert.", "Sin conexión con el servidor: los cambios se guardan y se sincronizan después.", "Pas de connexion au serveur – les modifications sont conservées et synchronisées plus tard.", "Nessuna connessione al server: le modifiche restano salvate e verranno sincronizzate.", "Geen verbinding met de server – wijzigingen blijven bewaard en worden later gesynchroniseerd.", "Sem conexão com o servidor – as alterações ficam salvas e serão sincronizadas depois.", "Brak połączenia z serwerem – zmiany zostaną zapisane i zsynchronizowane później."),
("win_session_expired", "Session expired – please sign out and sign in again.", "Anmeldung abgelaufen – bitte ab- und wieder anmelden.", "La sesión ha caducado: cierra sesión y vuelve a iniciarla.", "Session expirée – déconnecte-toi puis reconnecte-toi.", "Sessione scaduta: esci e accedi di nuovo.", "Sessie verlopen – log uit en opnieuw in.", "Sessão expirada – saia e entre novamente.", "Sesja wygasła – wyloguj się i zaloguj ponownie."),
("win_copy", "Copy as text", "Als Text kopieren", "Copiar como texto", "Copier en texte", "Copia come testo", "Kopiëren als tekst", "Copiar como texto", "Kopiuj jako tekst"),
("win_theme", "Theme", "Farbschema", "Tema", "Thème", "Tema", "Thema", "Tema", "Motyw"),
("win_yesterday", "Yesterday", "Gestern", "Ayer", "Hier", "Ieri", "Gisteren", "Ontem", "Wczoraj"),
("win_more_dates", "Start and end", "Beginn und Ende", "Inicio y fin", "Début et fin", "Inizio e fine", "Start en einde", "Início e fim", "Początek i koniec"),
("win_list", "List", "Liste", "Lista", "Liste", "Elenco", "Lijst", "Lista", "Lista"),
("win_kanban", "Kanban", "Kanban", "Kanban", "Kanban", "Kanban", "Kanban", "Kanban", "Kanban"),
("win_calendar", "Calendar", "Kalender", "Calendario", "Calendrier", "Calendario", "Kalender", "Calendário", "Kalendarz"),
("win_month", "Month", "Monat", "Mes", "Mois", "Mese", "Maand", "Mês", "Miesiąc"),
("win_week", "Week", "Woche", "Semana", "Semaine", "Settimana", "Week", "Semana", "Tydzień"),
("win_previous", "Previous", "Zurück", "Anterior", "Précédent", "Precedente", "Vorige", "Anterior", "Poprzedni"),
("win_more", "+%d more", "+%d weitere", "+%d más", "+%d autres", "+%d altre", "+%d meer", "+%d mais", "+%d więcej"),
("win_calendar_hint", "Drag tasks to another day · double-click a day to add a task", "Aufgaben auf einen anderen Tag ziehen · Doppelklick auf einen Tag legt eine Aufgabe an", "Arrastra tareas a otro día · doble clic en un día para añadir una tarea", "Glisse les tâches vers un autre jour · double-clic sur un jour pour ajouter une tâche", "Trascina le attività su un altro giorno · doppio clic su un giorno per aggiungerne una", "Sleep taken naar een andere dag · dubbelklik op een dag om een taak toe te voegen", "Arraste tarefas para outro dia · clique duas vezes em um dia para adicionar", "Przeciągnij zadania na inny dzień · kliknij dwukrotnie dzień, aby dodać zadanie"),
("win_new_task_on", "New task on %s", "Neue Aufgabe am %s", "Nueva tarea el %s", "Nouvelle tâche le %s", "Nuova attività il %s", "Nieuwe taak op %s", "Nova tarefa em %s", "Nowe zadanie na %s"),
("win_all_days", "All days", "Alle Tage", "Todos los días", "Tous les jours", "Tutti i giorni", "Alle dagen", "Todos os dias", "Wszystkie dni"),
("win_open_tasks", "open", "offen", "pendientes", "ouvertes", "aperte", "open", "abertas", "otwarte"),
("win_this_week", "This week", "Diese Woche", "Esta semana", "Cette semaine", "Questa settimana", "Deze week", "Esta semana", "Ten tydzień"),
("win_kanban_unavailable", "This project has no Kanban view on the server.", "Dieses Projekt hat auf dem Server keine Kanban Ansicht.", "Este proyecto no tiene vista Kanban en el servidor.", "Ce projet n'a pas de vue Kanban sur le serveur.", "Questo progetto non ha una vista Kanban sul server.", "Dit project heeft geen Kanban-weergave op de server.", "Este projeto não tem visualização Kanban no servidor.", "Ten projekt nie ma widoku Kanban na serwerze."),
("win_drag_hint", "Drag cards between columns", "Karten zwischen Spalten ziehen", "Arrastra tarjetas entre columnas", "Glisse les cartes entre les colonnes", "Trascina le schede tra le colonne", "Sleep kaarten tussen kolommen", "Arraste cartões entre colunas", "Przeciągaj karty między kolumnami"),
]


def net_placeholders(text: str) -> str:
    """Android %1$s / %d / %s → .NET {0} {1}."""
    import re
    counter = iter(range(100))
    text = re.sub(r"%(\d)\$[sd]", lambda m: "{" + str(int(m.group(1)) - 1) + "}", text)
    return re.sub(r"%[sd]", lambda m: "{" + str(next(counter)) + "}", text)


RESW_FOLDER = {"en": "en-US", "de": "de", "es": "es", "fr": "fr", "it": "it", "nl": "nl", "pt-BR": "pt-BR", "pl": "pl"}


def write_windows():
    from xml.sax.saxutils import escape
    root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "windows", "Taskunja.App", "Strings")
    for i, lang in enumerate(LANGS):
        lines = ['<?xml version="1.0" encoding="utf-8"?>',
                 "<!-- Generated by tools/strings.py – edit translations there. -->",
                 "<root>",
                 '  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>',
                 '  <resheader name="version"><value>2.0</value></resheader>',
                 '  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>',
                 '  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>']
        for row in S + WIN:
            assert len(row) == 1 + len(LANGS), row[0]
            lines.append(f'  <data name="{row[0]}" xml:space="preserve"><value>{escape(net_placeholders(row[1 + i]))}</value></data>')
        for key, per_lang in PLURALS.items():
            forms = per_lang[lang]
            lines.append(f'  <data name="{key}_one" xml:space="preserve"><value>{escape(net_placeholders(forms["one"]))}</value></data>')
            lines.append(f'  <data name="{key}_other" xml:space="preserve"><value>{escape(net_placeholders(forms.get("many", forms["other"])))}</value></data>')
        lines.append("</root>")
        out = os.path.join(root, RESW_FOLDER[lang], "Resources.resw")
        os.makedirs(os.path.dirname(out), exist_ok=True)
        with open(out, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(lines) + "\n")
        print("wrote", os.path.normpath(os.path.relpath(out, os.path.join(root, "..", "..", ".."))))



# ---------------------------------------------------------------------------------------------
# Linux app (.json, embedded). Shares all keys above; a key listed here replaces the Windows text.
# ---------------------------------------------------------------------------------------------
LNX = [
("win_autostart", "Start at login", "Bei der Anmeldung starten", "Iniciar al abrir sesión", "Démarrer à l'ouverture de session", "Avvia all'accesso", "Starten bij aanmelden", "Iniciar ao entrar na sessão", "Uruchamiaj po zalogowaniu"),
("win_autostart_desc", "Starts quietly in the background", "Startet unauffällig im Hintergrund", "Se inicia discretamente en segundo plano", "Démarre discrètement en arrière-plan", "Si avvia silenziosamente in background", "Start stil op de achtergrond", "Inicia discretamente em segundo plano", "Uruchamia się po cichu w tle"),
("win_close_to_tray", "Keep running in the background", "Im Hintergrund weiterlaufen", "Seguir en segundo plano", "Rester en arrière-plan", "Resta in background", "Op de achtergrond blijven draaien", "Continuar em segundo plano", "Działaj dalej w tle"),
("win_close_to_tray_desc", "Closing the window hides it, reminders keep working. Start Taskunja again to show it, Ctrl+Q quits.", "Schließen versteckt das Fenster, Erinnerungen funktionieren weiter. Erneutes Starten zeigt es wieder, Strg+Q beendet Taskunja.", "Cerrar oculta la ventana y los recordatorios siguen funcionando. Vuelve a abrir Taskunja para mostrarla, Ctrl+Q la cierra del todo.", "Fermer masque la fenêtre, les rappels continuent de fonctionner. Relance Taskunja pour l'afficher, Ctrl+Q quitte.", "Chiudere nasconde la finestra, i promemoria continuano a funzionare. Riavvia Taskunja per mostrarla, Ctrl+Q esce.", "Sluiten verbergt het venster, herinneringen blijven werken. Start Taskunja opnieuw om het te tonen, Ctrl+Q sluit af.", "Fechar oculta a janela e os lembretes continuam funcionando. Abra o Taskunja de novo para mostrá-la, Ctrl+Q encerra.", "Zamknięcie ukrywa okno, przypomnienia nadal działają. Uruchom Taskunja ponownie, aby je pokazać, Ctrl+Q kończy."),
("win_still_running", "Taskunja keeps running in the background so reminders arrive on time.", "Taskunja läuft im Hintergrund weiter, damit Erinnerungen pünktlich kommen.", "Taskunja sigue en segundo plano para que los recordatorios lleguen a tiempo.", "Taskunja reste en arrière-plan pour que les rappels arrivent à temps.", "Taskunja resta in background così i promemoria arrivano in tempo.", "Taskunja blijft op de achtergrond draaien zodat herinneringen op tijd komen.", "O Taskunja continua em segundo plano para que os lembretes cheguem na hora.", "Taskunja działa dalej w tle, aby przypomnienia przychodziły na czas."),
("win_about_desc", "Fast and lightweight Linux client for Vikunja", "Schneller und sparsamer Linux Client für Vikunja", "Cliente de Linux rápido y ligero para Vikunja", "Client Linux rapide et léger pour Vikunja", "Client Linux veloce e leggero per Vikunja", "Snelle en lichte Linux-client voor Vikunja", "Cliente Linux rápido e leve para o Vikunja", "Szybki i lekki klient Linux dla Vikunja"),
("lnx_hotkey_command", "Not available on this desktop. Create a shortcut in the system settings with this command: %s", "Auf diesem Desktop nicht verfügbar. Lege in den Systemeinstellungen ein Tastenkürzel mit diesem Befehl an: %s", "No disponible en este escritorio. Crea un atajo en los ajustes del sistema con este comando: %s", "Indisponible sur ce bureau. Crée un raccourci dans les paramètres système avec cette commande : %s", "Non disponibile su questo desktop. Crea una scorciatoia nelle impostazioni di sistema con questo comando: %s", "Niet beschikbaar op dit bureaublad. Maak in de systeeminstellingen een sneltoets met deze opdracht: %s", "Indisponível neste ambiente. Crie um atalho nas configurações do sistema com este comando: %s", "Niedostępne w tym środowisku. Utwórz skrót w ustawieniach systemu z tym poleceniem: %s"),
("lnx_update_page", "Open download page", "Downloadseite öffnen", "Abrir página de descarga", "Ouvrir la page de téléchargement", "Apri pagina di download", "Downloadpagina openen", "Abrir página de download", "Otwórz stronę pobierania"),
("lnx_update_text", "Taskunja %s is available.", "Taskunja %s ist da.", "Taskunja %s ya está disponible.", "Taskunja %s est disponible.", "Taskunja %s è disponibile.", "Taskunja %s is beschikbaar.", "O Taskunja %s está disponível.", "Dostępna jest Taskunja %s."),
("lnx_cut", "Cut", "Ausschneiden", "Cortar", "Couper", "Taglia", "Knippen", "Recortar", "Wytnij"),
("lnx_copy", "Copy", "Kopieren", "Copiar", "Copier", "Copia", "Kopiëren", "Copiar", "Kopiuj"),
("lnx_paste", "Paste", "Einfügen", "Pegar", "Coller", "Incolla", "Plakken", "Colar", "Wklej"),
("lnx_hour", "hour", "Stunde", "hora", "heure", "ora", "uur", "hora", "godzina"),
("lnx_minute", "minute", "Minute", "minuto", "minute", "minuto", "minuut", "minuto", "minuta"),
]


def write_linux():
    import json
    root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "linux", "Taskunja.Linux", "Strings")
    os.makedirs(root, exist_ok=True)
    for i, lang in enumerate(LANGS):
        texts = {}
        for row in S + WIN + LNX:
            assert len(row) == 1 + len(LANGS), row[0]
            texts[row[0]] = net_placeholders(row[1 + i])
        for key, per_lang in PLURALS.items():
            forms = per_lang[lang]
            texts[key + "_one"] = net_placeholders(forms["one"])
            texts[key + "_other"] = net_placeholders(forms.get("many", forms["other"]))
        out = os.path.join(root, RESW_FOLDER[lang] + ".json")
        with open(out, "w", encoding="utf-8", newline="\n") as f:
            json.dump(texts, f, ensure_ascii=False, indent=1)
            f.write("\n")
        print("wrote", os.path.normpath(os.path.relpath(out, os.path.join(root, "..", "..", ".."))))


if __name__ == "__main__":
    main()
