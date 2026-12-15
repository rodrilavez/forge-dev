package com.uni.library;

import com.uni.library.ui.MainMenu;
import com.uni.library.db.Database;

public class Main {
    public static void main(String[] args) {
        Database db = Database.getInstance();
        db.connect();
        new MainMenu(db).show();
    }
}
