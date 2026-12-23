export default [
  // {
  //   path: '/user',
  //   component: () => import('../pages/user/UserHome.vue'),
  //   meta: { title: '會員管理' }
  // },
  // {
  //   path: '/user/profile/:id(\\d+)',
  //   component: () => import('../pages/user/UserProfile.vue'),
  //   meta: { title: '會員資料' }
  // }
  {
    path: '/user/login',
    name: 'userlogin',
    component: () => import('@/pages/modules/user/UserLogin.vue'),
    meta: { title: '登入' },
  },
  {
    path: '/user/register',
    name: 'userregister',
    component: () => import('@/pages/modules/user/UserRegister.vue'),
    meta: { title: '註冊' },
  },
  {
    path: '/user/me',
    name: 'userme',
    component: () => import('@/pages/modules/user/UserMe.vue'),
    meta: { title: '我的帳戶', requiresAuth: true },
  },
  { path: '/user/login/callback', 
    name: 'userlogincallback', 
    component: () => import('@/pages/modules/user/UserLoginCallback.vue') 
  },
  {
  path: '/user/security/2fa',
  name: 'twostep',
  component: () => import('@/pages/modules/user/UserTwoStep.vue'),
  meta: { requiresAuth: true }
},
{ path: '/user/account', 
  name: 'account', 
  component: () => import('@/pages/modules/user/AccountInfo.vue'),
  meta: { requiresAuth: true }
},
  
  {path: '/user/rewards',
    name: 'rewards',
    component: () => import('@/pages/modules/user/UserRewards.vue'),
    meta: { requiresAuth: true }
  },
   { path: '/user/forgot',  
     name: 'userforgot',   
     component: () => import('@/pages/modules/user/ForgotPassword.vue') },
  {
  path: '/user/favorites',
  name: 'user-favorites',
  component: () => import('@/pages/modules/user/UserFavorites.vue'),
  meta: { requiresAuth: true }
}
];
