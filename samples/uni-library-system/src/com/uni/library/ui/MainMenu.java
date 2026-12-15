package com.uni.library.ui;

import com.uni.library.db.Database;
import com.uni.library.model.Book;
import com.uni.library.model.Member;
import java.util.Scanner;

// TODO: separate the menu from the database logic (proyecto de Ing. de Software II)
public class MainMenu {
    private final Database db;

    public MainMenu(Database db) { this.db = db; }

    public void show() {
        Scanner in = new Scanner(System.in);
        System.out.println("1) Add book  2) Add member  3) Lend book  0) Exit");
        int option = in.nextInt();
        if (option == 1) {
            System.out.print("Title: ");
            String title = in.next();
            db.execute("INSERT INTO books(title) VALUES('" + title + "')");
            System.out.println(new Book(title));
        } else if (option == 2) {
            System.out.print("Name: ");
            String name = in.next();
            db.execute("INSERT INTO members(name) VALUES('" + name + "')");
            System.out.println(new Member(name));
        } else if (option == 3) {
            System.out.println("Not finished yet");
        }
    }
}
