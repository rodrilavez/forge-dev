package com.uni.library.model;

public class Book {
    public String title;
    public boolean available = true;

    public Book(String title) { this.title = title; }

    public String toString() { return "Book: " + title; }
}
