# YMH219-ChatApp

Nesne Tabanli Programlama (YMH 219) dersi kapsaminda gelistirilen, TcpListener, TcpClient ve async/await kullanan Windows Forms sohbet uygulamasidir.

## Kullanilan Teknolojiler
* C# ve .NET Windows Forms (System.Net.Sockets, async/await)
* Visual Studio Insiders
* Harici NuGet paketi kullanilmamistir

## Kurulum ve Calistirma Adimlari
1. Depoyu bilgisayara klonlayin: git clone https://github.com/elifbaburhan/YMH219-ChatApp.git
2. Proje cozumunu veya projesini Visual Studio ile acin.
3. Projeyi derleyip (Ctrl + Shift + B) calistirin (F5).

## Temel Ozellikler
* TcpListener ve TcpClient ile asenkron (async/await) sunucu ve kullanici adli istemci baglantisi
* Zaman damgali mesajlasma, bagli istemci listesi guncelleme ve kopma/hata yonetimi
* OOP yapisi (ChatMessage, ChatServerService, ChatClientService)

## Ekran Goruntuleri
![Sohbet Ekrani 1](screenshots/chat1.png)
![Sohbet Ekrani 2](screenshots/chat2.png)
![Sohbet Ekrani 3](screenshots/chat3.png)

## Bilinen Sinirlamalar / Gelistirme Notlari
* Mesajlar satir bazli UTF-8 metin protokolu ile tasinir; ozel mesajlasma ve sifrelemeli baglanti bulunmamaktadir.

## Ogrenci Bilgileri
* **Ad - Soyad:** Elif Baburhan
* **Ogrenci Numarasi:** 250541022
