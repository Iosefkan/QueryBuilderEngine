// Initializes MongoDB with a sample database and collection
// Matching fields: customer_id, name, age, city

// Default init scripts run with admin user; create app DB and a user-less collection
db = db.getSiblingDB('database');

db.customers.drop();
db.customers.insertMany([
  { _id: 10, name: 'Zara', age: 23, city: 'Vienna' },
  { _id: 11, name: 'Yuki', age: 34, city: 'Tokyo' },
  { _id: 12, name: 'Oscar', age: 27, city: 'Oslo' },
  { _id: 13, name: 'Nina', age: 29, city: 'Prague' },
  { _id: 14, name: 'Ivan', age: 19, city: 'Kyiv' }
]);

// Ensure an index for potential lookups/sorts
db.customers.createIndex({ _id: 1 });
db.customers.createIndex({ age: 1 });
