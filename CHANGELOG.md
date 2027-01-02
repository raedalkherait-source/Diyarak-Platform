# Changelog

All notable changes follow Keep a Changelog conventions. Versions follow Semantic Versioning.

## [Unreleased]
- Show the number of a contractor only to those who ask for it, as for listings (ADR-0329)
- Show moderators when projects of two agencies have the same photos, and let a project with photos of a stopped account wait for them (ADR-0328)
- Show moderators when two contractors have the same photos of their work, and let a profile with photos of a stopped account wait for them (ADR-0327)
- Let owners of agencies and contractor profiles turn emails about new reviews off, in the settings or from the message (ADR-0326)
- Tell owners of agencies and contractor profiles of new reviews by email (ADR-0325)
- Limit an account to five reviews in 24 hours, and say why a review was refused (ADR-0324)
- Lead moderators from a review to the account that wrote it, and list the reviews of an account (ADR-0323)
- Neither show nor count the reviews of an account that was stopped, for as long as it is (ADR-0322)
- Bring back with one press the listings of an account that was stopped by mistake, without those that changed since (ADR-0321)
- Tell moderators when photos of a stopped account or of a listing that was taken down are added to a listing after its publication (ADR-0320)
- Tell owners before publishing that another listing of theirs has the same photos, and have drafts with photos of one that was taken down wait for a moderator (ADR-0319)
- Lead back to the form, with what was typed, when a browser that is signed in sent it without its session (ADR-0318)
- Keep reports, review stars and choices that were made before the page was ready, and keep the text of reports out of the address (ADR-0317)
- Upload photos that were chosen before the page was ready, instead of dropping them without a word (ADR-0316)
- Ask again for scripts that got lost while the style sheet was on its way, which left the page without working buttons (ADR-0315)
- Ask again for a style sheet that got lost before the page could notice, as happened on slow devices (ADR-0314)
- Hold listings with photos of a stopped account for moderators, and show them other listings with the same photos (ADR-0313)
- Add advice against fraud beside every number and a page with safety tips, and bring who signs in to review to the reviews (ADR-0312)
- Add a look by moderators at accounts with the phone number of a stopped one (ADR-0311)
- Add stopping an account from publishing, which takes down everything it had published (ADR-0310)
- Add going back to the earlier version by itself when an update does not work (ADR-0309)
- Add a weekly test that the backup can be restored, and a warning when it cannot (ADR-0308)
- Add the problems of the server to the daily email to moderators (ADR-0307)
- Add a warning in the review panel when work in the background fails 3 times in a row (ADR-0306)
- Add a daily step that keeps the site monitor on, and a warning in the review panel when it stops (ADR-0305)
- Add a reminder in the review panel when an update of the server is late (ADR-0304)
- Add a check to the site monitor that sign-in codes go out (ADR-0303)
- Fix moderators not being warned when the mail server refuses every address (ADR-0302)
- Add a question before a sign-in code goes to an address that looks mistyped (ADR-0301)
- Change sign-in codes to work for 15 minutes, also when a newer one was asked for (ADR-0300)
- Add a warning to the review panel while new visitors get no sign-in codes (ADR-0299)
- Change the fetching of images to try again when a download breaks off (ADR-0298)
- Fix notices and alerts being lost when the mail server refuses for a while (ADR-0297)
- Fix codes for made-up addresses using up a mailbox with a low hourly limit (ADR-0296)
- Add an hourly limit for emails beside the daily one (ADR-0295)
- Add a check of the mail records of the domain (ADR-0294)
- Add a daily limit for emails that keeps part of it for sign-in codes (ADR-0293)
- Add the name and the reason to notices about listings, projects and agencies (ADR-0292)
- Add a link to every search alert that stops them without signing in (ADR-0291)
- Change sign-in codes, notices and alerts from SMS to email (ADR-0290)
- Change the notices to owners to shorter texts that cost fewer parts (ADR-0288)
- Fix the offered provider of messages, since Twilio no longer delivers to Syria (ADR-0287)
- Change the test of the production stack to follow the launch guide (ADR-0286)
- Add one command that starts the platform, and a short launch guide (ADR-0285)
- Add a command that asks for the settings of a server in Arabic (ADR-0284)
- Add one command that prepares an empty server (ADR-0283)
- Fix checks that failed when one registry refused an image, by asking three in turn (ADR-0282)
- Add a sheet to print for the door, with a code that opens the listing (ADR-0281)
- Change where the images of the server come from, so that Docker Hub cannot stop an update (ADR-0280)
- Add the number of things that wait for moderators to the header (ADR-0279)
- Add listings to confirm and ending packages to the bell (ADR-0278)
- Add the number of unread notifications to the header of every page (ADR-0277)
- Add the decisions of moderators to the bell of owners (ADR-0276)
- Add news in the bell about the end of a featured period (ADR-0275)
- Add giving back paid days that a mistaken suspension took (ADR-0274)
- Fix backups that started within the same second (ADR-0271)
- Add the number of unusual prices to the review panel (ADR-0273)
- Add accepting an unusual price that is right (ADR-0272)
- Add sending backups outside the server, encrypted (ADR-0271)
- Add giving an account back to somebody who lost its number (ADR-0270)
- Add moving an account to another phone number (ADR-0269)
- Run the browser tests in the image that Playwright publishes (ADR-0268)
- Keep what is typed in profiles, projects and reviews when a session ends or the page is loaded again (ADR-0267)
- Add `deploy/test-sms.sh`, which sends one message through the SMS provider and says what it answered (ADR-0266)
- Fix pages for visitors who set larger letters: fields stayed small, and the bar with the number covered the listing (ADR-0265)
- Fix ratings, map buttons and turned photos that screen readers left out or misread, and check every page for such faults in CI (ADR-0264)
- Add `deploy/update.sh` and `deploy/save-backup.sh`, which update the server and put a backup into one file for another place (ADR-0263)
- Add `deploy/restore-server.sh`, which brings the platform back on a new server from the backup kept elsewhere (ADR-0262)
- Fix the file with one's data, which Safari showed instead of downloading, and erase the lists of the browser when an account is deleted (ADR-0261)
- Add warnings to the setup check for listings published without review and for example prices, and refuse an unknown review setting (ADR-0260)
- Add browser tests with the setting recommended for the launch, and of the rest of the moderators' panel (ADR-0259)
- Add changed prices and ended listings to the bell, and fix negotiable prices that were called changed (ADR-0258)
- Fix the bell on the account page: it tells of reviews, answers and new listings of saved searches (ADR-0257)
- Add public answers of agencies and contractors to their reviews (ADR-0256)
- Fix reviews that their authors could not delete, older reviews that could not be opened, and the ids of authors in the public list (ADR-0255)
- Add a way to sign in where too many numbers were asked for and where agencies and contractors are reviewed (ADR-0254)
- Fix SMS alerts for saved searches being offered where the server does not send them (ADR-0253)
- Fix signing in to lead back to the page, also after the session was ended on another device (ADR-0252)
- Add saving a listing or search right after signing in for a visitor who pressed save, and a button for SMS alerts after saving a search (ADR-0251)
- Fix pages that opened again for whoever went back at once from a pressed link (ADR-0251)
- Add `deploy/check-live.sh`, which visits the site after the first start and says what is wrong and where to look (ADR-0250)
- Add place, area and a hint about prices that are far off to the list of one's listings, before drafts are published together (ADR-0249)
- Fix forms that waited without end when a request stood still: they give up after 90 seconds and can be sent again (ADR-0248)
- Add a page for moderators with published listings whose price is far from comparable ones, and the price comparison on their review page (ADR-0247)
- Add a comparison of the price with listings nearby for its owner (ADR-0246)
- Add buttons that erase the last searches and the listings opened last (ADR-0245)
- Fix the privacy page, which left out lists that the browser keeps (ADR-0245)
- Add the conditions of a search above its results and in the lists of searches (ADR-0244)
- Fix the unreadable search history on the start page (ADR-0244)
- Add negotiable prices to the search and to the import (ADR-0243)
- Add «قابل للتفاوض» to the price of a listing (ADR-0242)
- Add a new listing that starts from the data of an existing one (ADR-0241)
- Fix slow searches with many filters among many listings (ADR-0240)
- Add «دمشق وريفها» as one place in the search (ADR-0239)
- Add a search filter for the day by which a property has to be free (ADR-0237)
- Fix presses lost to the contact bar on the page of a listing, and the page moving when the favourites button came (ADR-0238)
- Add search filters for the floor and parking spaces, and turn round ranges typed the wrong way (ADR-0236)
- Add districts to the estimator, and the median price per square metre of the district to the page of a listing (ADR-0235)
- Fix the favourites button, which said that a listing was saved before the server had answered (ADR-0232)
- Fix the link from a listing to the estimator, which opened with a flat in Damascus, and add dunums to the estimator (ADR-0234)
- Add search filters that fit the kind of property, and leave out those that no land can match (ADR-0233)
- Add forms that ask only what fits land and garages (ADR-0231)
- Fix choices in forms being missed on slow lines, and favourites lost when leaving the page at once (ADR-0232)
- Add an order of the search results by the price of a square metre (ADR-0230)
- Add dunums as a unit of area to the search filters (ADR-0229)
- Add dunums as a unit of area to the listing forms and import files, and keep the unit when a property is edited (ADR-0228)
- Add the price of a square metre to listings and the comparison, and fix areas in dunums shown as square metres there (ADR-0227)
- Add to the saved listings how a price has changed since the listing was saved (ADR-0226)
- Add the days of publication and of the last update to the page of a listing (ADR-0225)
- Add what a rent is paid for (month, year or day) to prices, forms and the import, and compare rents by the month (ADR-0224)
- Add the kind of commercial property, the number of bathrooms and the year of construction to the search (ADR-0223)
- Add the day from which a property is free to the listing forms, and fix English feature names in the comparison (ADR-0222)
- Add the year of construction, the parking spaces and the features to the import of listings from a file (ADR-0221)
- Add features to the search form, and the year of construction and parking spaces to the property forms (ADR-0220)
- Add search by word to listings, in the headline and the description (ADR-0219)
- Add a description to listings, and fix that the headline and price of a draft could not be changed (ADR-0218)
- Fix the site map, which search engines could not read, and the pages of a governorate, which hid themselves from them (ADR-0217)
- Add search by word to the directory of contractors, with the best rated first (ADR-0216)
- Add new Syrian pounds as the currency of amounts in pounds (ADR-0214)
- Add photos of the work to contractor profiles (ADR-0215)
- Fix photo uploads that did not go on when the connection came back at the moment they stopped (ADR-0215)
- Fix the newest listings on the home page, which repeated the featured ones (ADR-0213)
- Fix the currency button, which changed no price: prices are converted at the rate a visitor types (ADR-0212)
- Fix the order of search results by price and by area, which the API ignored (ADR-0211)
- Add the off-plan projects of an agency to its page, and a list of all of them (ADR-0210)
- Add photos to off-plan projects, shown on their pages, cards and shared links and to moderators (ADR-0209)
- Add a note for moderators when a published off-plan project or contractor profile changes its name, text or place (ADR-0208)
- Add a daily SMS to moderators while something waits for them at `/admin` (ADR-0207)
- Fix the contact form, which did nothing when pressed: messages now reach the moderators at `/admin/messages` (ADR-0206)
- Add terms of use, linked from the footer, the sign-in page and wherever something was taken down (ADR-0205)
- Add a list for moderators of what changes on listings after their publication (ADR-0204)
- Add the review of names of agencies before visitors see them (ADR-0203)
- Fix a saved listing that stayed in the form for a new one when its page was left at once on a slow phone (ADR-0142)
- Add the review of contractor profiles before their first publication (ADR-0202)
- Fix typing that was lost when a form was used the moment it answered on a slow phone (ADR-0142)
- Fix pages of owners and moderators that showed a failure of the server as an empty answer, such as no agency, no photos or no payment (ADR-0201)
- Add a public directory of agencies with search by name, city and governorate, verified agencies first (ADR-0200)
- Fix pages that now and then showed only their head and foot on iPhones until all scripts had arrived (ADR-0199)
- Fix a link pressed while photos are sent, which could lead back to the listing instead of the page it names (ADR-0198)
- Add a check that refuses the name of a verified agency to others, and show moderators agencies with the same name (ADR-0197)
- Add reports on agencies, and let moderators take an agency down with its projects and badge (ADR-0196)
- Add confirmation of a contractor's phone number by a code before the profile is published (ADR-0195)
- Add reports on contractors, and a page where moderators take profiles down (ADR-0194)
- Add review of off-plan projects before their first publication, under the setting for listings (ADR-0193)
- Add notices to agencies about decisions on their projects, and a way to ask for another look (ADR-0192)
- Add the number to call to the page of an off-plan project (ADR-0190)
- Add reports on off-plan projects, and a page where moderators take projects down (ADR-0191)
- Fix the search page, the listing page and the search box of the home page on wide screens (ADR-0188)
- Fix pages that a photo covered when their style sheet got lost, by asking for it again (ADR-0189)
- Add a command that prepares and checks a new server before its first start (ADR-0187)
- Fix a press on "publish" that could do nothing right after photos were uploaded (ADR-0186)
- Fix the moderation page, which hid what waits on a phone and showed codes instead of words (ADR-0185)
- Fix the forms of contractors and off-plan projects and the public page of a project, which had no styles (ADR-0184)
- Fix the owner's page of a published listing, which began with a form to pay instead of its state and photos (ADR-0183)
- Add the choice of the largest package of an agency, and turn on the pausing of listings nobody confirms for 60 days (ADR-0182)
- Fix pages that stayed incomplete on weak connections: a script that got lost is asked for again (ADR-0181)
- Fix the page of an owner's listings, which on phones began with a screen full of buttons (ADR-0180)
- Fix a new listing that replaced the one before it when the answer about that one was lost (ADR-0179)
- Fix the tables of prices and comparisons, which hid the currency and other columns on phones (ADR-0178)
- Add the publisher's number at the lower edge of phones, and fix the comparison bar, which hid the last links of every page there (ADR-0177)
- Add turning a listing's photos with a finger, and fix the way back, which left the page while a large photo or the menu was open (ADR-0176)
- Fix the sign-in, which lost the place for the code when a phone loaded the page again, and let people change a mistyped number (ADR-0175)
- Fix the floor field, in which iPhones could not enter a basement, and read Arabic digits in agency packages (ADR-0174)
- Fix fields that made iPhones enlarge the page, and links too small for a finger (ADR-0173)
- Fix pages on iPhones that stayed incomplete after a lost file, and try every change in the iPhone's browser engine (ADR-0172)
- Fix updates that left the server without the security fixes of PostgreSQL, Caddy, Node.js and .NET (ADR-0171)
- Add Next.js 16 to the portal, with repairs that keep signing in possible on older phones (ADR-0170)
- Fix eight known vulnerabilities by updating Next.js, and watch the portal's packages every day (ADR-0169)
- Add a list for moderators of the pages that failed in visitors' browsers (ADR-0168)
- Fix signing in, new listings, the comparison and the layout on phones without updates (ADR-0167)
- Fix pages that keep old texts or fail while the browser translates them (ADR-0166)
- Fix a pressed link sometimes doing nothing until it was pressed again (ADR-0165)
- Fix deleted accounts, signed-out devices and removed moderators coming back with a restored backup (ADR-0164)
- Add a message a week before an agency's package ends, one message instead of many for listings to confirm, and buttons to confirm or resume them together (ADR-0163)
- Fix a signed-out device keeping its access for up to an hour, and saved agencies, contractors and projects answering with their old version (ADR-0162)
- Fix public pages failing for everyone when a contractor or project was stored with a reserved word as its governorate, and errors after a double press on payments, photos, reviews and moderators (ADR-0161)
- Fix the API answering 500 to a double press on saving a search, a contractor profile or a review, and to text that cannot be stored (ADR-0160)
- Fix the API answering 500 to text in place of a number, and build its request handlers ahead of time so that it starts and is tested faster (ADR-0159)
- Fix buttons that ignored presses while a page was still loading, and the light flash before the dark theme (ADR-0158)
- Fix edits of a listing that were lost by adding photos or publishing, and a publish button that did nothing while the page was loading (ADR-0157)
- Add share buttons for the owner of a listing, put photos and publishing before the long form, and correct the highest number of views (ADR-0156)
- Add invitations to publish on the home page and in empty lists, and a sign-in link in the header and menu (ADR-0155)
- Add suggestions to searches that find nothing: which condition to drop, and listings without it (ADR-0154)
- Fix logs that could fill the server's disk (ADR-0153)
- Fix error pages for visitors during an update, and Caddy settings that an update did not take over (ADR-0152)
- Fix photos taking many seconds to appear when several visitors come right after a restart (ADR-0151)
- Fix the API taking every database connection when very many requests arrive at once, and add measured numbers of visitors (ADR-0150)
- Fix the stars of a review for keyboards and fingers, and the focus after reporting a listing, and add a browser test of a moderator's work (ADR-0149)
- Fix the keyboard focus, which was lost after most buttons, so that people without a mouse and with a screen reader keep their place (ADR-0148)
- Fix a project or an agency package that was added twice when the form was sent again after a lost answer (ADR-0147)
- Add going on with an upload of photos after the connection was lost, without choosing them again and without adding one twice (ADR-0146)
- Fix the buttons for the phone number, saving and comparing, which gave a wrong reason when the server did not answer (ADR-0145)
- Fix the retry button of the error page, which never helped when a file of the page was missing, and add a message on pages that did not load completely (ADR-0144)
- Add tests of the portal in a browser to CI, and fix pages and forms that disappeared when their map did not load (ADR-0143)
- Add keeping what was typed for a new listing after a reload or a new sign-in, and fix forms that blamed the connection when the session had ended (ADR-0142)
- Fix buttons that hid failures or claimed success, and Enter in a reason for refusing, which approved an agency or a payment (ADR-0141)
- Fix new listings that were added twice when the form was sent again after a lost connection (ADR-0140)
- Fix forms that lost what was typed when the connection dropped (ADR-0139)
- Fix forms that hid their errors and lost what was entered, and four faults for screen readers and keyboards (ADR-0138)
- Add the area, rooms, floor, finishing and legal status of a property to imports (ADR-0137)
- Add an Excel workbook with lists to choose from as the ready file for imports (ADR-0136)
- Add searching an owner's listings within a status (ADR-0135)
- Add tests of migrations, queries and locks against a PostgreSQL server (ADR-0134)
- Fix simultaneous requests passing the listing quota and the limit of sign-in messages per number (ADR-0133)
- Fix listings being repeated when an import file is uploaded again (ADR-0132)
- Add importing listings from Excel workbooks (.xlsx) without saving them as CSV (ADR-0131)
- Add publishing or deleting several drafts at once from the list of listings (ADR-0130)
- Fix owners seeing only 100 of their listings in random order, and add pages, status filters and a search to their list (ADR-0129)
- Fix the listing import refusing or garbling files saved by Excel, and add a ready file with Arabic columns (ADR-0128)
- Fix numbers typed in Arabic digits or with thousands separators being refused, ignored or cut short in sign-in, search, listings and projects (ADR-0127)
- Fix the district search missing listings whose district is spelled differently or entered as the city, and count all spellings of a district together in price reports (ADR-0126)
- Add shrinking photos on the phone before upload, which makes uploads several times faster and accepts photos of more than 10 MB (ADR-0125)
- Fix people on one mobile network using up each other's limits, by counting signed-in users apart and giving addresses larger limits (ADR-0124)
- Add limits on what sign-in codes can cost: ten a day per number, and a pause for new numbers when too many go unused (ADR-0123)
- Add a content security policy that runs only the portal's own scripts (ADR-0122)
- Add a check of the live site from outside the server, which tells the owner when it is down (ADR-0121)
- Add sign-in codes that do not arrive to the problems on the review panel (ADR-0120)
- Add server problems to the review panel: overdue backups, a nearly full disk and photo files that cannot be deleted (ADR-0119)
- Fix daily backups storing every photo again, by keeping each photo once across all backups (ADR-0118)
- Fix failing backups deleting the last good ones, and add a backup health check and commands to verify and restore a backup (ADR-0117)
- Fix photo files staying on disk when they could not be deleted or an upload was cut off, by retrying every hour (ADR-0116)
- Add an SMS to owners when their payment for a featured period is confirmed or rejected, keep the payment on their page when the listing is paused, and start paid days only while the listing is published (ADR-0115)
- Fix valid sign-ins being lost when the answer to a renewal never reaches the phone or the API is down: the phone goes on with its previous token for a day, and the dashboard shows a waiting page that tries again by itself instead of the login page (ADR-0114)
- Add a page saying that a listing was sold or rented for 90 days, and show ended listings apart in saved listings without counting them towards the limit (ADR-0113)
- Fix resized listing photos staying available after the listing ended, and one visitor's photos counting against everyone; phones download about half as much (ADR-0112)
- Fix public pages still showing listings, agencies and contractors that were no longer public; pages are now at most 30 seconds old (ADR-0111)
- Fix pages wider than the phone screen, such as every listing with four photos or more
- Fix the app icons, the manifest and the offline page missing from the deployed portal (ADR-0074)
- Add optional pausing of listings nobody confirms, after asking their publishers by SMS a week before (ADR-0110)
- Add withdrawing a listing from review, and tell publishers before they publish that it will be reviewed (ADR-0109)
- Add optional review before publication, so moderators approve or reject the first listings of new publishers (ADR-0108)
- Add moderator management from the review panel for administrators (ADR-0107)
- Add an optional fallback SMS provider, and fix SMS failures answering with HTTP 500 and sending a code up to 4 times (ADR-0106)
- Add a link to the review panel for moderators on their account page, which now loads its data at once (ADR-0105)
- Fix uploads accepting photos with too many pixels, which strained image resizing (ADR-0104)
- Fix owner and moderator listing pages loading every photo whole, by showing small previews (ADR-0103)
- Add reporting reviews to moderators, and fix listing reports being refused behind the proxy (ADR-0102)
- Fix owner and admin pages often not showing a saved change, by removing their loading skeletons (ADR-0101)
- Fix the listing page's edit, property, upload, payment and publish forms staying on "saving" on published listings (ADR-0100)
- Add photo reordering and cover choice for listings, and fix uploads refused after deleting early photos (ADR-0099)
- Add a signed-in devices list in settings, with sign-out for each device (ADR-0098)
- Add hourly deletion of sign-in codes a day after they were requested and of sessions a day after they expired or were signed out, on by default (`SignInDataCleanup:*`) (ADR-0097)
- Add SMS notices to agency owners when moderators verify or reject their agency or assign or revoke a package, using the owner notice settings (`OwnerNotices:*`) (ADR-0096)
- Add median prices to price reports and base the value estimator on the median price per square metre, so one mistyped price no longer skews them (ADR-0095)
- Add SMS notices to listing owners when moderators suspend, keep suspended or reinstate their listing, sent in a daytime window and off by default (`OwnerNotices:*`) (ADR-0094)
- Add review requests for suspended listings: owners ask for a review, moderators see requests first and can keep a listing suspended with a new note, and the owner status buttons now refresh the page reliably
- Fix saved-search alerts never reaching subscribers after the first 200 checked, and use the right Arabic form for the count in the alert message
- Add a review page for each listing in moderation, showing photos, details and past decisions in any status, so suspended listings can be checked before reinstating
- Fix the footer jumping while uncached pages load, and add verified agency pages to the sitemap
- Fix deleting a contractor profile, which left its reviews behind, and remove the reviews already orphaned
- Add the price per square metre to price reports and `/prices`, and fix `/tools/estimator` and `/compare`, which never loaded their data
- Fix listing photos in container builds, which pointed at localhost, and the `/my/projects` and `/my/contractor` pages, which never loaded the owner's projects or profile
- Fix the WhatsApp button on `/contact`, which opened a placeholder link; it now opens a chat with the support number, and cards in the contact, tools, contractor and project grids line up again
- Add agency package management for moderators: find any agency by name or owner phone at `/admin/agencies`, see its current quota and package history, assign packages and revoke active ones behind a confirmation (ADR-0086)
- Add a public page per contractor with reviews, call and WhatsApp buttons, and fix the contractor directory's specialty filter, which returned an error for every specialty (ADR-0085)
- Add review moderation: moderators list every agency and contractor review at `/admin/reviews` and delete abusive or fake ones with a required reason, recorded in the moderation log without the review text; public reviews and ratings update at once after a review is added, deleted or removed; delete buttons on `/admin/reviews` and `/my/projects` are now readable outlined buttons (ADR-0084)
- Add a moderation log: every moderator decision (suspending or reinstating a listing, dismissing reports, verifying or rejecting an agency, assigning or revoking a package, confirming or rejecting a payment) is recorded in the same transaction with who made it, when, the note and short details; moderators read it at `/admin/log`, and failed decisions leave no entry (ADR-0083)
- Fix dark mode colours: error and success messages, listing and project status badges and danger buttons now follow the theme instead of staying light pastel, and the home hero, card badges and agency avatar no longer put white text on light teal (2.5:1); the WhatsApp button (3.5:1) and notification badge (4.0:1) now meet WCAG AA; the contrast test covers status tokens in all themes and rejects hard-coded status colours
- Add account data export: `GET /api/account/export` and a download button on the portal settings page give the signed-in user a JSON file with their phone accounts, sessions, properties, listings with photo metadata and statistics, favorites, saved searches, reviews, contractor profiles, agency and payment orders, without token hashes, photo files or other users' data (ADR-0082)
- Add a privacy policy page at `/privacy`, linked from the footer, the sitemap and a new FAQ entry on deleting an account, describing only what the platform does: what is collected, who sees it, third parties, cookies, retention and 14-day backups, and self-service deletion; correct the FAQ answer that said exact map locations are not stored (ADR-0081)
- Add self-service agency closure: `DELETE /api/market/agency?version=N` and a confirmed form on the agency page remove the agency with its packages, off-plan projects and reviews in one transaction, warn about an active package first, and keep the owner's listings as personal listings; agency owners can then delete their account (ADR-0080)
- Add account deletion: `DELETE /api/account` and a confirmed form on the portal settings page permanently erase the user's phone account, sessions, listings with photos, properties, favorites, saved searches, reviews and contractor profile in one transaction; payment orders are kept with the user unlinked, and agency owners are refused until the agency is closed (ADR-0079)
- Speed up public listing search (home page 93 ms -> 3 ms in the database, page 500 489 ms -> 52 ms) by paging featured and regular listings separately instead of sorting every published listing on the featured flag; load the moderation queue's reported listings in one query instead of one per listing (336 -> 4 queries); count saved-search new results in SQL instead of loading up to 100 listings per search
- Fix agency package revocation ignoring the agency in the URL (a moderator on agency B's page could revoke agency A's package; now 404); IDOR audit of 45 cross-user checks on the real stack, with cross-user tests for reviews, saved searches, contractors, off-plan projects and payments
- Fix soft 404 on listing, agency and project pages: missing ids now return HTTP 404 (existence check in a segment layout above the loading Suspense boundary, memoised so the page does not fetch twice) instead of 200 with the not-found page
- Fix portal behaviour when the API is down or slow: public calls time out after 8 s instead of streaming a skeleton forever, detail and list pages show a noindex "service unavailable" state with retry, sign-in shows an inline connection error; agency and project pages gain full Open Graph and Twitter metadata
- Fix portal accessibility: axe-core audit of 10 pages went from 50 violations (41 serious contrast) to 0; darker accent and `--on-accent` token, keyboard-operable listing gallery with focus return, visible mobile menu icon, heading order, and a CSS contrast test
- Update `actions/checkout` to v7 in all workflows and `Microsoft.Extensions.TimeProvider.Testing` to 11.1.0 (supersedes Dependabot PRs stuck on merge conflicts)
- Fix flaky tracing middleware tests: each test now matches its own request by a unique `traceparent` trace id instead of capturing activities from test classes running in parallel
- Fix the API crashing at startup in Development when saved-search alerts are disabled: `SendSavedSearchAlertsUseCase` is now registered only when alerts are enabled, like the alert worker
- Add `ix_market_listing_favorites_listing_id` index so per-listing favorite counts use an index-only scan instead of a full table scan
- Fix contractors, off-plan projects and reviews tables never being created: register their migrations with EF, regenerate the model snapshot, add a design-time DbContext factory and migration integrity tests; fix Release build errors from the Meziantou.Analyzer 3 upgrade
- Fix OG/Twitter image production build failure by replacing system font with explicit Cairo Arabic font (Satori font parser compatibility)
- **Tests**: Add 6 startup configuration validation tests (missing/empty connection string, successful startup, health, root, version endpoints)
- Added 6 content negotiation integration tests (Accept header handling, JSON content type, quality-value preference)
- Added 429 (rate limit) and 500 (server error) response metadata to OpenAPI operation transformer for all endpoints
- Added graceful shutdown lifecycle logging with IHostApplicationLifetime hooks (startup time, shutdown initiation, total uptime)
- Added centralized JSON serialization via ConfigureHttpJsonOptions (camelCase naming, JsonStringEnumConverter)
- Added structured startup diagnostics logging (version, environment, runtime, endpoint count) via source-generated LoggerMessage
- **Tests**: Add 6 JSON serialization contract tests (camelCase naming, RFC 7807 structure, content types, media type validation)
- **Tests**: Add 5 DI container validation integration tests (service resolution, use case registration, route count, TimeProvider)
- Added architecture tests for code quality conventions: no DateTime.Now/UtcNow, no Thread.Sleep, no sync-over-async, no warning suppression (21→25 tests)
- **Tests**: Add 6 authentication behavior integration tests (missing/malformed/expired/wrong-audience tokens, valid access, anonymous endpoints)
- Added endpoint metadata completeness tests (summary, tag consistency, tag capitalization, request body declaration)
- Add forwarded headers integration tests (trusted proxy, untrusted proxy, ForwardLimit)
- **Tests**: Add 5 correlation ID middleware integration tests (echo, auto-generation, overlong rejection, max length, traceId propagation)
- Add request timeout integration tests (6 tests: default/upload policy registration, 30s/60s timeouts, 504 status code)
- Add Kestrel server limits integration tests (5 tests: body size, header count, header size, liveness, security headers)
- Add integration tests for request decompression middleware (5 tests: gzip, brotli, deflate, uncompressed, corrupted)
- Add integration tests for StatusCodePages ProblemDetails responses (5 tests: 404, 415, traceId, structure, unauthenticated)
- Return structured ProblemDetails (application/problem+json) for HTTP error status codes (404, 405, 406, 408, 415, 429) with trace ID correlation
- Add request decompression middleware: accept gzip, brotli and deflate Content-Encoding on request bodies
- Harden Kestrel server limits: 5 MB max body, 50 max headers, 32 KB header cap, 30s header timeout, min data rate (slow-loris protection)
- Add 6 integration tests for health check JSON response format (content type, status values, totalDuration, entries structure, camelCase)
- Add structured JSON response writer for health check endpoints (/health, /health/live, /health/ready) with per-check status, duration, and tags
- Expand architecture test enforcement: sealed classes in application/integration layers, file-scoped namespaces, no direct HttpClient instantiation (17 → 21 tests)
- Add 6 CORS policy integration tests (preflight allowed/disallowed origins, simple requests, any-header, POST method)
- Add 7 security headers integration tests (X-Content-Type-Options, X-Frame-Options, CSP, Permissions-Policy, Referrer-Policy)
- Add 5 response compression integration tests (Brotli preference, gzip fallback, decompressibility, Vary header)
- Add 6 ErrorResultMapper integration tests (ProblemDetails structure, extensions, validation mapping, content type)
- Apply `dotnet format` to 33 files for consistent code style enforcement
- Add 5 API versioning integration tests (query-string, header, default fallback, body parity, public endpoint)
- Add 8 output caching integration tests (cached endpoints, identical responses, query-string separation, auth exclusion)
- Add 8 integration tests for logging and log enrichment middleware (log levels, scope enrichment, UserId)
- Add 4 GlobalExceptionHandler integration tests (500 ProblemDetails, content type, RFC 9110 type, no leaked details)
- Add 4 API route contract snapshot tests (expected routes, no unexpected routes, operation IDs, uniqueness)
- Add 6 integration tests for TracingMiddleware (activity tags, error status, server kind)
- Add 4 endpoint authorization audit integration tests (mutating auth, moderation auth, public GET, endpoint count)
- Add 7 OpenAPI document validation integration tests (operationId, tags, uniqueness, 401 responses, info section)
- Add named Upload timeout policy (60s) for photo upload and CSV import; convert static HashSet to FrozenSet
- Add WithName operation IDs to all 82 minimal API endpoints for typed client generation (NSwag, Kiota)
- Enhance .dockerignore to exclude tests (249MB), docs, scripts and IDE files from Docker build context
- Add ActivitySource distributed tracing middleware for OpenTelemetry-compatible observability
- Add 7 error handling integration tests (ProblemDetails format, traceId, 401, content type, security headers)
- Optimise Dockerfile.api restore layer caching by copying .csproj files individually before source copy
- Inline remaining ToProblem wrappers and RequireActor duplicates from 5 endpoint files (~30 lines removed)
- Add 8 integration tests for middleware stack (correlation ID, security headers, compression, auth)
- Consolidate remaining 10 ToProblem methods into ErrorResultMapper with status override and HEAD support, removing ~80 lines
- Extract shared PaginationParser from 3 endpoint files, removing ~60 lines of duplicated query-string parsing
- Add HTTP resilience handler (retries, circuit breaker, timeout) for SMS gateway HttpClient via Microsoft.Extensions.Http.Resilience
- Replace custom IClock/SystemClock with .NET TimeProvider across 46 files; use FakeTimeProvider in tests
- Add GlobalExceptionHandler (IExceptionHandler) for structured ProblemDetails error responses with LoggerMessage logging
- Add OpenAPI operation transformer for automatic error response metadata (401/403 for auth endpoints, 400/422 for mutating endpoints)
- Extract shared GetRequiredUserId extension method on IAuthenticatedActorAccessor, removing 8 duplicated private methods (~70 lines)
- Extract shared ErrorResultMapper to replace 6 duplicated ToProblemDetails methods across endpoint files (~120 lines removed)
- Fix NU1903 high-severity vulnerability by pinning Microsoft.Bcl.Cryptography to 10.0.16 (GHSA-jhxf-6qff-p2jg)
- Update Microsoft.AspNetCore and EF Core packages from 10.0.15 to 10.0.16
- Add GlobalUsings.cs to centralize 6 common using directives, removing 58 lines of per-file boilerplate
- Add integration tests for system endpoints (version, health, liveness, readiness)
- Refactor Program.cs: extract CorrelationIdMiddleware, SecurityHeadersMiddleware, and InfrastructureServiceCollectionExtensions (389 → 273 lines)
- Add /api/version endpoint for deployment verification (version, environment, .NET runtime)
- Add log enrichment middleware with UserId, RequestPath, and RequestId for production debugging
- Add architecture tests for circular references, sealed domain classes, and module isolation
- Update README with comprehensive project documentation covering all features
- Add Meziantou.Analyzer for enhanced code quality checks with appropriate suppressions
- Add local development docker-compose (PostgreSQL 17) for quick onboarding
- Configure 30-second graceful shutdown timeout for safe deployments
- Add OpenAPI document info (title, version, description) via document transformer
- Add OpenAPI tags and summaries to all 17 endpoint groups for better API documentation
- Add API versioning via header and query string (Asp.Versioning.Http), defaulting to v1.0
- Add structured request logging middleware with severity by status code (Info/Warning/Error)
- Add HSTS for non-development environments and suppress Kestrel Server header
- Add 60-second output caching for public read-only endpoints (contractors, off-plan projects, price reports, agencies, reviews)
- Add Brotli and gzip response compression for HTTPS responses (CompressionLevel.Fastest)
- Migrate remaining 8 test factories to use RegisterDefaultStubs, eliminating ~400 more lines of duplicated DI stubs
- Bump EF Core and ASP.NET Core packages from 10.0.11 to 10.0.15 (resolve NuGet version conflict)
- Extract TestApiFactoryBase with shared JWT/config/factory setup, reducing ~850 lines of duplicate code across 15 test files
- Extract 17 shared test doubles into TestDoubles.cs, removing ~4,200 lines of duplicate code across 22 test files
- Fix 12 older integration test files with missing DI stubs; all 597 tests now pass
- Add integration tests for bulk import endpoint (auth, agency, valid/invalid CSV) and price report endpoints (governorate/district reports)
- Add integration tests for off-plan project endpoints (public list/get, create, publish, delete, agency requirement)
- Add integration tests for contractor endpoints (list public, create, duplicate, publish, delete, auth)
- Add integration tests for review endpoints (list, rating, create, delete, duplicate, self-review)
- Add integration tests for agency endpoints (get/save agency, public page, quota, verification, auth)
- Add integration tests for statistics endpoints (view beacons, get/list statistics, ownership, cache headers)
- Add integration tests for saved search endpoints (create, list, delete, mark-seen, set-alerts, auth, validation)
- Add integration tests for payment endpoints (catalog, create order, my orders, promotion, auth, duplicate conflict)
- Add integration tests for favorite endpoints (add, remove, get status, list, auth, cache headers)
- Add expanded tests for final application types (OffPlanProjectErrors, ConstructionStatus, AreaPriceReportEntry, ListingStatistic, ListingStatisticsErrors, PublishedListingProjection)
- Add expanded tests for remaining application types (ModerationErrors, ModerationAction, moderation constants, ReviewErrors, CreateReviewCommand, SubjectRating, ContractorErrors, SaveContractorCommand, AgencyPackageErrors)
- Add expanded tests for app records and errors (AgencyErrors, SaveAgencyCommand, ListingFavoriteErrors, GetListingContactErrors, ListingContactDetails, CreatePropertyCommand, UpdatePropertyCommand, FavoriteListingPage)
- Add expanded tests for PhoneAuthenticationErrors, PhoneVerificationOutcome, AgencyVerificationStatus, BulkImport types, and page records
- Add expanded tests for application error definitions (reflection-based code uniqueness, type validation, dot-notation format across 15 error classes)
- Add expanded tests for RefreshTokens and PhoneVerificationCode (token structure, parsing, hashing, challenge-bound matching)
- Add expanded tests for HttpSmsGatewayOptions validation (endpoint, method, encoding, placeholders, auth, headers, timeout)
- Add expanded tests for DomainEvent, SystemClock, ErrorType, and Result (id generation, singleton, enum values, success/failure lifecycle)
- Add expanded tests for property module enums and AreaUnit (PropertyCategory, FinishingLevel, FurnishingQuality, CommercialPropertySubtype, LegalTitleType, PropertyFeature, SyrianGovernorate)
- Add expanded tests for ListingContext and listing module enums (validation, equality, all enum values, photo format extensions)
- Add expanded tests for StatisticsCalendar and PhoneAccount (Damascus timezone conversions, date boundaries, constructor validation, equality)
- Add expanded tests for ListingReport and ListingContactOptions (report lifecycle, all reasons, Restore roundtrip, contact channel validation)
- Add expanded tests for CountryCode, LanguageCode, and User (normalization, validation, ChangeEmail domain events)
- Add expanded tests for GeoCoordinate, EmailAddress, and PhoneNumber (boundary values, validation, TryCreate, normalization, equality)
- Add expanded tests for PaymentOrder (Restore roundtrip, note trimming/boundary, all methods/products, error code uniqueness, PaymentPrice equality)
- Add expanded tests for UpdateListingPatch and application records (HasChanges logic, field preservation, contact details, pagination pages)
- Add expanded tests for PublicApproximateLocation (grid snapping, zero/negative/polar coordinates, midpoint rounding, idempotency, same-cell convergence)
- Add expanded tests for PublishedListingSearchCriteria and PublishedMapArea (IsValid validation, coordinate bounds, NaN/Infinity, maximum span, search criteria records)
- Add expanded tests for ListingPhotoSanitizer (EXIF orientation parsing, format detection, malformed input, idempotency)
- Add expanded tests for MarketPaginationLinkHeader (null/whitespace guards, overflow, link format, URL encoding, case-insensitive query exclusion)
- Add expanded tests for MarketListingUpdateRequestParser (version validation, full patch, headline/context/price/date/contact edge cases, case-insensitive enums)
- Add expanded tests for PublicMarketListingEntityTag (determinism, agency fingerprint, collection tag variations, null guards, weak prefix, featured flag)
- Add expanded tests for MarketPropertyCreateRequestParser (minimal/full requests, invalid roots, missing fields, negative values, features validation, location parsing, case-insensitive enums)
- Add expanded tests for MarketPropertyRecordMapper (minimal property roundtrip, negative floor, dunum area, Syrian fields, version, partial location/area rejection, features)
- Add expanded tests for MarketListingRecordMapper (lifecycle roundtrips, contact options, SYP currency, published-at, invariant violation guards)
- Add expanded tests for SavedSearch (constants, AlertSince boundary logic, default state, summary/alert-run records, error code uniqueness)
- Add expanded tests for ListingSubjectReference (null guard, inequality, empty guid, hash consistency)
- Add expanded tests for AgencyPackage (constants, note boundary/trimming/newlines, IsActive expiry edge cases, Restore roundtrip, quota boundaries)
- Add expanded tests for OffPlanProject (constants, name boundaries, all ConstructionStatus values, price validation, description max/normalization, district boundary, Restore roundtrip, control chars)
- Add expanded tests for Property aggregate (constants, all categories/legal titles/finishing levels, floor boundaries, room/parking zeros, ReplaceDetails clears optionals, commercial subtype validation)
- Add expanded tests for UserSession (constants, revoke idempotency, IsActive boundary, grace period boundary, Restore roundtrip, stale does not rotate)
- Add expanded tests for PhoneVerificationChallenge (IsOpen boundary, correct code after failures, null/negative guards, Restore roundtrip, phone preservation)
- Add expanded tests for Listing aggregate (publish timestamp, status properties, suspend from paused, null guards, editing in all editable states, moderation note lifecycle, restore validation)
- Add expanded tests for Agency (constants, control chars, description normalization, city/registration/note limits, boundary names, verification lifecycle edges)
- Add expanded tests for Contractor (constants, boundary names, idempotent publish/unpublish, all 10 specialties, update validation)
- Add expanded tests for Review (constants, boundary comment length, empty/CR normalization, mid-range ratings)
- Add expanded tests for ListingPhoto (boundary sizes/positions, StorageKey format, undefined format throws)
- Add expanded tests for PropertyAddress (minimal/full Syrian address, location/governorate equality)
- Add expanded tests for ExternalIdentity (null guards, record equality, case sensitivity)
- Add expanded tests for Percentage (ToString, AsFraction, struct equality, boundary values, default struct)
- Add expanded tests for ListingPrice (zero price, OnRequest equality, currency comparisons, SYP currency)
- Add expanded tests for ListingHeadline (null rejection, ToString, Arabic text, inequality)
- Add expanded tests for ListingAvailableFromDate (ISO date formatting, inequality, MinValue, padding)
- Add expanded tests for ListingContext value object (role/intent inequality, all valid combinations, invalid enums)
- Add tests for ClaimsPrincipalExternalIdentityExtensions (identity extraction, missing/empty/duplicate claims, null guard)
- Add expanded tests for AggregateRoot/DomainEvent (event ordering, clear, null event, unique ID, custom time, entity equality)
- Add expanded tests for Money (multiply, divide, comparison operators, Zero, ToString, CompareTo mismatch)
- Add expanded tests for Currency (TryCreate, static constants, ToString, null/whitespace guards)
- Add expanded tests for Entity (equality/inequality operators, null equality, GetHashCode, Equals overloads)
- Add tests for ValueObject (component equality, different types, null, Equals object overload)
- Add expanded tests for Result/Result<T> (invariant violations, IsFailure, generic error preservation)
- Add expanded tests for Guard (NotNull, NotNullOrWhiteSpace, NotNegative, InRange — all paths)
- Add expanded tests for PagedResult<T> (page navigation, null/zero/negative guards, rounding)
- Add expanded tests for Specification<T> (parameterized specs, triple chaining, Not-of-And)
- Add expanded tests for Area (unit conversions, Dunum↔Hectare, equality, boundaries)
- Add expanded tests for API Contracts (ApiResponse, PagedResponse, FilterContract, ProblemContract, SortContract)
- Add expanded tests for Error record (factory methods, equality), PageRequest (Skip calculation, boundaries), and BusinessRule (check/exception lifecycle)
- Add tests for LanguageCode domain primitive (BCP 47 validation, subtags, whitespace trimming)
- Add tests for CountryCode domain primitive (ISO 3166-1 alpha-2, uppercase normalization, Syria constant)
- Add tests for PublicMarketListingEntityTag.MatchesIfNoneMatch (If-None-Match header parsing, weak prefix, wildcard, case sensitivity)
- Add tests for OidcAuthenticationOptions.Load (issuer/audience validation, HTTPS requirement, wildcard rejection)
- Add tests for ModeratorOptions.Load (E.164 phone validation, deduplication, rejection of invalid formats)
- Add tests for MarketPaginationLinkHeader (Link header generation, prev/next logic, query preservation)
- Add tests for JwtAccessTokenIssuer (JWT creation, claim validation, signing key, custom lifetime)
- Add tests for PhoneAuthenticationOptions.Load (config validation, issuer/audience/key/lifetime/sender rules)
- Add expanded tests for PhoneNumber, EmailAddress, and GeoCoordinate domain primitives (Create/TryCreate, validation, equality)
- Add tests for SavedSearchAlertOptions (validation, SMS message formatting, defaults)
- Add tests for PhoneAccount identity entity (construction, record equality)
- Add domain tests for ListingReport aggregate (construction validation, resolve lifecycle, Restore roundtrip)
- Add tests for PublishedMapArea validation (coordinate bounds, span limits, non-finite values)
- Add tests for StatisticsCalendar (Damascus UTC+3 date rollover and local hour)
- Add tests for PhoneVerificationCode (generate format, IsWellFormed validation, challenge-bound hashing, constant-time Matches)
- Add tests for RefreshTokens (create/parse roundtrip, format validation, SHA-256 hashing, constant-time HashEquals)
- Add domain tests for PaymentOrder aggregate (create validation, lifecycle, double-decide guards)
- Add tests for PublicApproximateLocation and UseCaseRegistration (grid snapping, convention scanning)
- Add tests for TrustedProxy and ClientRateLimiting service collection extensions (proxy validation, rate limit guards)
- Add tests for MarketListingUpdateRequestParser (JSON patch parsing and validation)
- Add tests for SyrianGovernorate enum completeness (14 governorates, contiguous values)
- Add domain tests for AgencyPackage aggregate (quota, expiry, revoke, note sanitization)
- Add domain tests for Agency verification workflow (request, verify, reject, rename reset)
- Add domain tests for OffPlanProject aggregate in Company module (validation, price range, publish guards)
- Add domain tests for Contractor aggregate in Company module (validation, lifecycle, update)
- Add domain tests for Review aggregate in Company module (rating, comment validation, guard clauses)
- Add tests for status and moderation label completeness (listingStatusLabels, closureReasonLabels, reportReasonLabels)
- Add architecture test ensuring all projects are included in the solution file
- Add backend tests for UseCaseRegistration assembly scanning
- Add tests for listing edit form validation (parseListingEditForm)
- Add tests for property form value extraction and merge replacement logic (propertyFormValues, mergePropertyReplacement)
- Add tests for agency ID validation and label utility completeness (isAgencyId, label, verificationStatusLabels)
- Replace 56 manual use case registrations with convention-based assembly scanning
- Add tests for site helpers and SEO structured data (siteUrl, jsonForScript, breadcrumbStructuredData, faqStructuredData)
- Add tests for listing form parsing and validation (parseListingForm)
- Add tests for session cookie helpers and SEO indexability (tokenExpiryMs, needsRenewal, isIndexableSearch)
- Add tests for search utility functions (toApiQuery, parseBbox, formatBbox, pageHref, savedSearchQuery)
- Add tests for phone, currency, errors, and redirects utilities (normalizePhone, convertPrice, errorMessage, safeNextPath)
- Add prefers-contrast: more CSS for strengthened borders on panels, cards, and buttons
- Add forced-colors (Windows High Contrast) CSS support for buttons, panels, badges, and focus indicators
- Add tests for statistics and geo utility functions (isLikelyBot, niceMax, insideSyria, parseCoordinates)
- Add tests for format and contact utility functions (formatPrice, formatFloor, isListingId, whatsAppLink, displayPhone)
- Add /.well-known/security.txt endpoint (RFC 9116) for vulnerability disclosure
- Add loading skeletons to remaining dashboard pages (/my/projects, /my/new, /my/contractor, /my/import)
- Add loading skeleton states to publisher dashboard pages (/my, listings, agency, settings, favorites, searches)
- Add role="status" to featured listing confirmation and listing notes save feedback
- Add role="alert" to agency rejection, listing suspension, and payment rejection messages
- Add role="alert" to quota exhaustion warning on publisher dashboard
- Add ARIA roles to login page expired-session and signed-out status messages
- Add breadcrumb structured data (JSON-LD) to project detail page
- Add breadcrumb structured data (JSON-LD) to estimator and mortgage calculator pages
- Add missing className="field" to project form labels for consistent styling
- Add aria-label to my-projects publish/unpublish and delete buttons for screen reader disambiguation
- Add role="status" to settings page save confirmation for screen reader announcement
- Add accessible text and title to verified badge on projects page for screen readers
- Add role="alert" to offline page for screen reader announcement
- Hide decorative stars and improve rating text on contractors page for screen readers
- Add role="alert" to 404 not-found page for screen reader announcement
- Add aria-label to listing detail aside landmark for screen reader navigation
- Remove redundant aria-live from search results section to reduce screen reader noise
- Add rel="noopener noreferrer" to admin page target=_blank links
- Remove duplicate tab stop from ListingCard image link for keyboard navigation
- Add distinct aria-label to ambiguous "view all" links on home page for screen reader disambiguation
- Add visually hidden heading to home page stats-bar section for screen reader navigation
- Clear setTimeout timers on unmount in ShareButtons and ListingNotes to prevent stale state updates
- Add visually hidden heading to home page quick-links section for screen reader navigation
- Use semantic `<ul>`/`<li>` with `role="list"` for reviews list
- Fix Web Share API hydration mismatch in ShareButtons (move detection to useEffect)
- Wrap search history in `<nav>` landmark with semantic `<ul>`/`<li>`
- Use semantic `<ul>`/`<li>` with `role="list"` for recently viewed list
- Add `<head>` (charset, viewport, title) and `role="alert"` to global error page
- Add `aria-invalid` and `aria-describedby` to login form inputs for screen reader error association
- Split manifest SVG icon into separate `any` and `maskable` entries to fix Chrome DevTools warning
- Consolidate scattered print CSS rules into single `@media print` block; add missing selectors for back-to-top, lightbox, compare toggle, and listing notes
- Add favicon metadata to root layout (SVG + PNG + Apple touch icon); remove redundant manual link
- Wrap contact page email and WhatsApp links in semantic `<address>` elements
- Fix `ar-SY` → `ar-SY-u-nu-latn` locale for package expiry date (consistent Western numerals)
- Remove duplicate `search-utils.test.ts` (consolidated into `search.test.ts`)
- Fix pre-existing TS errors in format and seo tests — zero type errors across the portal
- Add `aria-busy` to all 8 loading skeleton pages for screen reader suppression during transitions
- Add `enterKeyHint` to form inputs (contractor, contact, agency, feature listing) for mobile keyboard UX
- Expand search utility tests: `firstValue`, `formatBbox`, `parseBbox` edge cases (201 total tests)
- Wrap displayed dates in semantic `<time dateTime>` elements in saved searches page and feature listing panel
- Add `nofollow` to external WhatsApp and Telegram share/contact links
- Add explicit `type="button"` to projects page toggle button
- Add `maxLength` to decimal input fields (livingArea, priceAmount)
- Add `role="list"` to styled `<ul>` elements for Safari VoiceOver accessibility
- Add `format-detection` meta tag to prevent mobile auto phone linking
- Add width/height to photo grid images to reduce layout shift
- Add tests for `websiteStructuredData` and `organizationStructuredData` (191 total)
- Replace `type="number"` with `inputMode="numeric"`/`inputMode="decimal"` on project form inputs
- Add `maxLength` to numeric inputs in search filters and project form
- Fix star rating keyboard accessibility (add Space key) and per-star `aria-label`
- Expand unit tests for contact, redirects, and agency utilities (193 total)
- Add canonical URL to home page for complete canonical coverage
- Add `aria-label` to home page search form for screen reader landmark navigation

### Added
- Unit tests for `label()` utility and all 14 label record maps
  (labels, status, moderation) — 189 tests total.
- `role="alert"` on the error boundary page so screen readers
  immediately announce unexpected errors.
- `enterKeyHint="search"` on district text inputs in home page hero and
  search filters so the mobile keyboard shows a search button.
- `spellCheck={false}`, `dir="ltr"` and `autoCapitalize="off"` on the
  agency registration number input for proper code/ID entry.
- Unit tests for format utilities (`formatNumber`, `formatPrice`,
  `formatArea`, `formatFloor`, `formatLocation`, `photoSrc`) — 167
  tests across 17 files.
- Dark-mode `theme-color` meta tag so the mobile browser address bar
  matches the page background in dark mode (`#12171a`).
- `scope="col"` on column headers and `scope="row"` on compare row
  labels (`td` → `th`) in compare and price tables for proper screen
  reader cell-to-header association.
- Visually-hidden `<caption>` on all tables (compare, price report,
  listing stats) so screen readers announce table purpose.
- `role="status"` on form success messages in contractor profile and
  review submission so screen readers announce successful actions.
- `role="status"` and `aria-label` on all 8 loading skeleton pages so
  screen readers announce loading state during route transitions.
- Unit tests for agency ID validation (`isAgencyId`) and verification
  status labels — 147 tests across 17 files.
- Metadata with `robots: noindex` and proper title on the 404 not-found
  page to prevent search engine indexing.
- `type="tel"` and `inputMode="tel"` on contractor phone input for
  proper mobile phone keyboard.
- `dateTime` attribute on `<time>` elements in review dates, admin
  order/report dates and package expiry for SEO and assistive technology.
- `aria-current="page"` on active mobile navigation links, matching
  desktop NavLink behavior for screen reader parity.
- Unit tests for contact utilities (`isListingId`, `nearestForwardedFor`,
  `whatsAppLink`, `displayPhone`) and redirect safety (`safeNextPath`)
  — 141 tests across 16 files.
- `referrerPolicy="no-referrer"` on external WhatsApp and Telegram links
  in share buttons, contact button and contact page to prevent leaking
  the current page URL to third-party messaging services.
- Expanded print styles: hide skip-link, noscript banner, compare bar,
  currency/theme toggles, search filters, save-search form and
  notification center for cleaner printed pages.
- `role="alert"` on contractor form, project creation and review section
  error messages for immediate screen reader announcement.
- Unit tests for search utilities: `firstValue`, `parseBbox`,
  `formatBbox`, `toApiQuery`, `pageHref` and `savedSearchHref`
  (129 tests across 16 files).
- `autoCapitalize="off"` on OTP code, payment reference and contact
  email inputs; `spellCheck={false}` on payment reference and contact
  email to suppress mobile auto-capitalization and spell-check.
- Explicit `aria-label` on ambiguous search range inputs (price-max
  "السعر إلى" and area-max "المساحة إلى") for screen reader clarity.
- `translate="no"` on displayed phone numbers, payment references and
  registration numbers to prevent browser auto-translation corruption.
- `spellCheck={false}` on login phone, OTP code, currency exchange rate
  and contractor phone inputs to suppress meaningless spell-check underlines.
- `<meta name="color-scheme" content="light dark">` for native browser
  dark mode on scrollbars, form controls and system UI.
- `loading="lazy"` and `decoding="async"` on listing editor photo
  thumbnails for off-screen rendering performance.
- `rel="noopener noreferrer"` and `target="_blank"` on the contact page
  WhatsApp link to prevent reverse tabnapping on external navigation.
- Direct `formatNumber` unit tests (zero, negatives, decimals, large
  values) and unknown-currency fallback test for `formatPrice` (112 total).
- `enterKeyHint` on login phone ("send"), OTP code ("done") and currency
  rate ("done") inputs for contextual mobile keyboard action labels.
- `autocomplete` attributes on contact form (name, email) and contractor
  profile form (name, tel) for browser autofill support.
- Search results count announced by screen readers via `aria-live="polite"`.
- Skip-to-content link now moves focus into `<main>` with `tabIndex={-1}`.
- `viewport-fit: cover` and `env(safe-area-inset-*)` padding on header
  and footer for notched iPhones in PWA mode.
- Active navigation indicator: `NavLink` component sets
  `aria-current="page"` on the current section's link, with a brand-colour
  underline so users see where they are.
- `Cross-Origin-Embedder-Policy: credentialless` header for cross-origin
  isolation alongside the existing COOP header.
- `<noscript>` fallback banner in the root layout for visitors with
  JavaScript disabled.
- Expanded `Permissions-Policy` to block payment, USB, Bluetooth,
  magnetometer, gyroscope and accelerometer browser APIs.
- Middleware matcher refined to skip `manifest.json`, `sw.js` and icon
  files, avoiding unnecessary token-renewal on static PWA requests.
- Unit tests for `convertPrice` currency conversion (7 tests); function
  extracted to `lib/currency.ts` for testability.
- Offline page auto-reconnect: listens for browser `online` event and
  reloads automatically when connectivity returns.
- `Cross-Origin-Resource-Policy: same-origin` and `Cache-Control: immutable`
  on listing photo routes.
- Service worker v3: bounded photo cache (100 entries max), pre-cached
  `icon.svg` and `manifest.json`.
- AI scraper protection: robots.txt blocks GPTBot, ChatGPT-User, CCBot,
  Google-Extended, anthropic-ai, ClaudeBot, Bytespider and Amazonbot.
- Content-Security-Policy header: `frame-ancestors 'none'`,
  `base-uri 'self'`, `form-action 'self'`.
- PWA manifest: `scope`, `orientation`, `prefer_related_applications`
  for a richer install experience.
- Currency toggle accessibility: `aria-expanded` on rate editor,
  `aria-label` with current currency, Escape key cancels editing.
- Listing notes `aria-expanded` toggle and indicator dot `aria-label`.
- Share button copy feedback: visual "تم النسخ ✓" confirmation and
  `aria-live` region for screen readers. `.sr-only` utility class.
- Notification center keyboard: Escape to close, focus return to bell,
  `aria-expanded`, `aria-haspopup`, dynamic unread count label.
- Gallery lightbox accessibility: focus trap, auto-focus close button,
  `aria-modal` and descriptive aria-label with photo index;
  `aria-roledescription="معرض صور"` on the gallery container.
- Mobile navigation keyboard accessibility: Escape key closes the panel,
  Tab focus is trapped within the overlay, and focus returns to the
  hamburger button on close.
- Default OpenGraph image (1200×630 edge-rendered PNG) for branded social
  sharing previews on WhatsApp, Facebook, Telegram and Twitter/X.
- Twitter Card metadata (summary_large_image) and twitter-image on all pages.
- OpenGraph defaults (type, siteName, locale) in root layout.
- Compare page added to sitemap.xml.
- Loading skeleton for project detail page (`/projects/[id]`).
- Cross-Origin-Opener-Policy and X-Permitted-Cross-Domain-Policies
  security headers.
- Footer columns wrapped in `<nav>` landmarks with aria-label for
  screen reader navigation.
- Unit tests for `safeNextPath` open-redirect prevention, `errorMessage`
  error code mapper, and `jsonForScript` XSS-safe serialiser.
- DNS prefetch and preconnect hints for OpenStreetMap tile server.
- Metadata (title, description, canonical, OpenGraph) on compare, mortgage
  calculator and value estimator pages via layout.tsx files.
- Compare page added to sitemap.xml.
- PWA manifest: `id`, `categories` and keyboard shortcuts (search, prices,
  my listings).
- Unit tests for `errorMessage` (known codes, status fallbacks) and
  `jsonForScript` (XSS escaping, line separators, round-trip fidelity).
- Unit tests for `breadcrumbStructuredData` and `faqStructuredData` helpers.
- OpenGraph metadata on all public pages: tools, FAQ, contact, search
  (dynamic title/description from filters).
- Canonical URLs on all public pages: tools, FAQ, contact, contractors,
  projects (hub and detail), prices, search — consolidates link equity.
- FAQPage structured data (JSON-LD) on /faq — enables Google FAQ rich
  results with expandable Q&A in search.
- Global error boundary (global-error.tsx) for root layout crashes.
- HSTS header (2-year max-age, includeSubDomains, preload) and
  X-DNS-Prefetch-Control for faster external resource resolution.
- Mobile hamburger navigation: slide-in panel on screens ≤768px with
  overlay backdrop, body scroll lock, and auto-close on route change.
- Enhanced footer: three-column responsive grid with browse, services,
  and about sections; dynamic copyright year.
- Noindex on all private pages: /my/* layout and /offline layout prevent
  search engine indexing of authenticated and utility pages.
- Route-specific loading skeletons for listing detail, contractors,
  projects, prices, and agency detail pages.
- Enhanced service worker (v2): cache-first for Next.js static assets
  and listing photos, pre-cached PWA icons, old cache cleanup.
- Portal-wide inline style sweep: replaced virtually all inline styles with
  CSS classes across pages and components (ReviewSection, RecentlyViewed,
  Gallery, ShareButtons, SearchHistory, import, my/projects, listing detail,
  offline, contractor form). Only Next.js Image `objectFit` remains.
- Breadcrumb navigation added to search, compare, tools hub, FAQ, contact,
  projects (hub and detail), and prices (with drill-down level) pages.
- Projects page polish: filter chips, construction status badges with color
  coding (planned=blue, under construction=amber, completed=green), styled
  project cards with grid layout.
- Prices page polish: styled price table with hover rows and highlighted
  averages, governorate filter chips, back-link for drill-down.
- Tools pages polish: breadcrumb on hub, CSS classes on mortgage calculator
  and value estimator.
- Review section CSS: form, cards, star rating, time display all use classes.
- Recently viewed sidebar CSS: item cards with headline/price layout.
- Utility CSS classes: form-error, form-success, narrow-form, code-block,
  card-actions, spaced-top, price-hero, disclaimer, clickable, offline-page.
- Contractors page polish: replaced inline styles with CSS classes, added
  breadcrumb navigation, filter chips with active state, styled contractor
  cards with consistent rating stars.
- Agency page polish: star rating display and review count in header,
  listing count, breadcrumb navigation with structured data.
- Back-to-top button: floating button appears after scrolling 400px, smooth
  scrolls to top; hidden in print.
- Search pagination: page number links alongside prev/next buttons with
  current page highlighted.
- Dashboard stats cards: total listings, published count, 30-day views and
  contact reveals shown as prominent cards at the top of `/my`.
- Home page: featured listings section showing paid featured listings above latest,
  platform stats counters (governorates, property types, free tools).
- Photo lightbox: click gallery image to open fullscreen overlay with keyboard
  navigation (arrows, Escape), prev/next buttons and counter; body scroll locked.
- Custom error pages: styled 404 page with error code and action buttons,
  client error boundary with retry, skeleton loading states for general
  pages and search results with shimmer animation.
- Search UX: sort selector (newest, price ascending/descending, largest area),
  living area range filters (min/max m²), and result count display.
- Related listings section on listing detail pages: server-rendered grid of up
  to 4 similar listings matching governorate, category and transaction intent.
- Enhanced sharing preview: richer OpenGraph and Twitter Card meta tags on
  listing pages with area, room count, site name, locale and large image card.
- Private listing notes: collapsible per-listing notepad on detail pages, stored
  in localStorage, never shared; indicator dot when a note exists.
- Neighborhood info section on listing detail pages: governorate description,
  contextual links to similar listings, area prices and the value estimator.
- Real-estate tools hub (`/tools`): mortgage payment calculator with sliders for
  principal, term and interest rate; property value estimator using live price
  report data per governorate and category. Footer link and sitemap entries.
- SEO structured data: BreadcrumbList JSON-LD on listing detail, contractors,
  projects, prices, FAQ and contact pages; WebSite JSON-LD with SearchAction
  for sitelinks search box; Organization JSON-LD on the home page.
- Accessibility: skip-to-content link, `focus-visible` outlines on all interactive
  elements, gallery keyboard navigation (arrow keys) with prev/next buttons and
  counter overlay, `alt` text on listing card images.
- Performance: lazy loading for below-fold listing card images, `prefers-reduced-motion`
  media query disabling animations and transitions.
- Contact page (`/contact`) with email, WhatsApp and a structured inquiry form.
- FAQ page (`/faq`) with 12 collapsible questions covering registration, publishing,
  payments, search, verification, privacy, reviews, comparison and currency.
- Footer navigation links to FAQ and contact pages.
- Sitemap expanded with `/faq` and `/contact`.
- Notification center: bell icon on the dashboard showing new listings from saved
  searches; read/unread tracking in localStorage.
- User settings page (`/my/settings`): preferred currency, exchange rate, default
  governorate and notification preferences, all persisted in localStorage.
- Listing comparison: select up to 4 listings to compare side-by-side in a table
  with all property details; persistent sticky bar and compare toggle on listing pages.
- Multi-currency price display: USD/SYP toggle on search results with user-editable
  exchange rate stored in localStorage; compare page respects the chosen currency.
- Theme toggle: manual light/dark/system switch in the header; respects
  `prefers-color-scheme` and persists choice in localStorage.
- Print styles: clean print layout for listing detail pages, hides navigation
  and interactive elements.
- CSS fix: added `--border` alias for `--line` so inline styles render borders
  correctly in both themes.
- Home page quick links: shortcuts to contractors directory, off-plan projects and price reports.
- Search history: recent searches saved locally and shown as chips on the home page.
- Share buttons on listing detail pages (WhatsApp, Telegram, copy link, native share).
- Recently viewed listings sidebar on listing detail page (client-side, localStorage).
- SEO: expanded sitemap with contractors, projects, prices and specialty filter pages;
  OpenGraph metadata on contractors, projects, prices and agency detail pages;
  JSON-LD structured data on project detail pages.
- User reviews: authenticated users rate contractors and agencies (1–5 stars with optional comment);
  one review per user per subject; public review list and average rating at
  `/api/market/public/reviews`; review form on contractor cards; authors can delete their own
  reviews; review section on agency detail page (ADR-0078).
- Contractors directory: users create a contractor profile with specialty, governorate and phone;
  public browsing at `/contractors` with governorate and specialty filters, management at
  `/my/contractor`; navigation link in header (ADR-0077).
- Area price reports: aggregated average, min and max prices per governorate and district,
  split by transaction intent and property category; public API at `/api/market/public/price-reports`,
  portal page at `/prices` with governorate drill-down; navigation link in header (ADR-0076).
- Off-plan projects: agencies list upcoming construction projects with unit count, price range
  and expected completion; public browsing at `/projects` with governorate filter, agency
  management at `/my/projects`; navigation link in header (ADR-0075).
- Progressive Web App (PWA): installable on home screen, offline fallback page,
  web app manifest with Arabic metadata and icons (ADR-0074).
- CSV bulk import for agencies: upload a CSV file to create properties and draft listings
  in bulk (max 200 rows). API: `POST /api/market/import/csv`, portal: `/my/import` (ADR-0073).
- Agency packages and listing quotas: moderators assign quota packages to agencies;
  `PublishListingUseCase` enforces the limit (default free quota: 5). Dashboard shows
  quota bar. API: `GET /api/market/quota`, moderation package CRUD (ADR-0072).
- Featured listings and payment orders: owners submit a payment request (bank transfer,
  Syriatel Cash, MTN Cash) to feature their listing for 7 or 30 days; a moderator confirms
  or rejects the payment; confirmed listings appear first in search results with a "★ مميز"
  badge. Catalog is configuration-driven (`Payments:Products:*`, `Payments:Methods:*`).
  Public response ETag bumped to v6 (ADR-0071).
- SMS alerts for saved searches: opt-in per search, at most one daily summary SMS per user
  within a daytime window, off by default (`SavedSearchAlerts:*`) (ADR-0070).
- Map-area search: `bbox=south,west,north,east` on public search (matched on the snapped grid
  so it cannot locate a building) and "ابحث في هذه المنطقة" on the search map (ADR-0069).
- Real-estate agency pages: agency profile at `/my/agency`, public `/agencies/{id}` with the
  agency's listings, moderator verification with a ✓ badge on the agency page and its listings;
  renaming removes verification (ADR-0068).
- Publisher statistics: daily views (bot-filtered beacon, owner views excluded), contact
  reveals and favorites per listing, with a 30-day chart on the listing editor and totals on
  `/my` (ADR-0067).
- Saved searches with in-site "new since last visit" counts (`/my/searches`, `/api/market/saved-searches`),
  listing publication time (`first_published_at`) and newest-first public search; portal search
  caches are invalidated when listings change (ADR-0066).
- Maps: publishers can pin the property on a map; visitors see only an approximate 500 m area
  on the listing page and a map of search results. The public API exposes
  `property.location.approximate` snapped to a 0.004° grid, never the exact point. Tile provider
  configured with `MAP_TILE_URL`/`MAP_ATTRIBUTION` (ADR-0065).
- Favorites: signed-in users save published listings from the listing page and find them under
  `/my/favorites`; `GET|PUT|DELETE /api/market/favorites/{id}` and `GET /api/market/favorites`;
  migration `MarketListingFavorites` (ADR-0064).
- Draft listings can be deleted permanently, together with their photos and an otherwise unused
  property: `DELETE /api/market/listings/{id}?version=` and a portal button (ADR-0063).
- Portal: publishers can edit property details (location, area, rooms, floor, legal title,
  finishing, features) of a listing that is not closed. Fields the portal does not show are
  preserved, and edits made elsewhere in the meantime are reported instead of overwritten.
- `Messaging:Sms:Http:BasicAuthUsername` for SMS providers that use HTTP Basic authentication,
  such as Twilio API keys; a Twilio example in the development runbook and `api.env.example`.
- Long-lived sessions: rotating 30-day refresh tokens with reuse detection, refresh, logout and
  logout-all endpoints, and automatic renewal in the portal middleware (ADR-0062).
- Search-engine visibility: `robots.txt`, `sitemap.xml`, schema.org `RealEstateListing` data,
  canonical URLs, and `noindex` on deep filter combinations; listing photos served as resized
  AVIF/WebP (ADR-0061).
- Production container deployment: API, migrations and portal images, a single-server compose
  stack with Caddy HTTPS, PostgreSQL and scheduled backups, `ReverseProxy:KnownNetworks`, CI
  image builds, and an Arabic operations runbook (ADR-0060).
- Configurable HTTP SMS gateway (`Authentication:Phone:OtpSender = HttpGateway`,
  `Messaging:Sms:Http`) for production one-time codes; delivery failures return `503`
  (ADR-0059).
- Listing reports by visitors, a moderation queue, and moderator suspend, reinstate and dismiss
  actions; `/admin` in the portal; moderators configured by verified phone number (ADR-0058).
- Listing lifecycle after publication: edit price, headline, contact and photos; pause and resume;
  close as sold, rented or withdrawn (ADR-0057).
- Publisher dashboard in the portal: phone sign-in with an httpOnly session cookie, "my listings",
  a one-page listing form with Arabic validation, photo upload and deletion, and publishing
  (ADR-0056).
- Contact the publisher by phone call or WhatsApp using the publisher's verified number, revealed
  on demand with its own rate limit; portal contact button with a pre-filled WhatsApp message
  (ADR-0055).
- `ReverseProxy:KnownProxies` to trust `X-Forwarded-For` from known proxies only (ADR-0055).
- Arabic right-to-left public portal (`src/Frontend/Diyarak.Portal`, Next.js): home, search
  with Syrian filters, listing detail with photo gallery; server-rendered (ADR-0054).
- Listing photos (JPEG/PNG/WebP, up to 30 × 10 MB) with metadata stripping that removes EXIF
  GPS location, owner-only management, and immutable cacheable public photo URLs (ADR-0053).
- Phone-number sign-in with one-time codes and platform-issued access tokens:
  `POST /api/auth/phone/request` and `POST /api/auth/phone/verify` (ADR-0052).
- Syrian market Property details: governorate, district, legal title type, finishing level,
  floor number, building floor count, and local utility features (ADR-0051).
- Public Listing filters for governorate, district, legal title type, finishing level, and floor.

### Changed
- Published and Paused listings can be edited. Only Closed listings are read-only (supersedes the
  Draft-only rule of ADR-0029).
- Public listing ETags include photo identifiers.
- Property street, house number, and postal code are now optional (ADR-0051).
- Domain primitives (`CountryCode`, `Currency`, `LanguageCode`, `PhoneNumber`) use
  `[GeneratedRegex]` source generator instead of `RegexOptions.Compiled`.

### Security
- Per-client (IP-partitioned) rate limiting on all API routes, with `Retry-After` (ADR-0050).
- Public Listing pagination is bounded to a 10,000-row result window (ADR-0050).
- `GET /` no longer discloses the hosting environment.
- `docker/.env` is no longer tracked.

## [1.0.0] - 2026-08-03

### Added
- Agency packages and listing quotas: moderators assign quota packages to agencies;
  `PublishListingUseCase` enforces the limit (default free quota: 5). Dashboard shows
  quota bar. API: `GET /api/market/quota`, moderation package CRUD (ADR-0072).
- Enterprise repository bootstrap targeting .NET 10 LTS.
- Foundation libraries, tests, CI/CD, development services, documentation, and governance files.
