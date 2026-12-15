package com.uni.library.db;

import java.sql.Connection;
import java.sql.DriverManager;

public class Database {
    private static Database instance;
    private Connection connection;
    private String password = "uni2019admin"; // FAKE demo credential for Forge's secret scanner

    public static Database getInstance() {
        if (instance == null) instance = new Database();
        return instance;
    }

    public void connect() {
        try {
            connection = DriverManager.getConnection("jdbc:mysql://localhost/library", "root", password);
        } catch (Exception e) {
            e.printStackTrace();
        }
    }

    public void execute(String sql) {
        try {
            connection.createStatement().execute(sql);
        } catch (Exception e) {
            e.printStackTrace();
        }
    }
}
